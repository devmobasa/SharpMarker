using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Foundation;

namespace SharpMarker.WindowsLauncher;

public enum WindowsStartupRegistration
{
    Absent,
    Registered,
    MissingLauncher,
    BrokenInstallation,
    Collision,
    RemovalPending
}

/// <summary>The current user's opt-in Startup shortcut for one stable installation.</summary>
[SupportedOSPlatform( OsPlatformNames.Windows )]
public sealed class WindowsPreviewStartup
{
    private readonly WindowsPreviewInstallation _installation;

    private readonly string _directory;

    private readonly FileOperations _files;

    internal WindowsPreviewStartup( WindowsPreviewInstallation installation, string startupDirectory, FileOperations? files = null )
    {
        _installation = installation;
        _directory = NativeFiles.ResolvePath( startupDirectory );
        _files = files ?? FileOperations.Durable;
    }

    /// <param name="installation">The installation whose launcher the shortcut starts.</param>
    public static WindowsPreviewStartup ForCurrentUser( WindowsPreviewInstallation installation )
    {
        var startup = Environment.GetFolderPath( Environment.SpecialFolder.Startup, Environment.SpecialFolderOption.DoNotVerify );
        if ( !Path.IsPathFullyQualified( startup ) )
        {
            throw new IOException( "The current user's Windows Startup folder is unavailable." );
        }

        return new( installation, startup );
    }

    internal string ShortcutPath => Path.Combine( _directory, ShortcutName );

    public WindowsStartupRegistration Status( )
    {
        if ( WindowsShortcutRemoval.IsDeletePending( ShortcutPath ) )
        {
            return WindowsStartupRegistration.RemovalPending;
        }

        if ( !NativeFiles.Exists( ShortcutPath ) )
        {
            return WindowsStartupRegistration.Absent;
        }

        using var directory = NativeFiles.OpenDirectory( _directory );
        var registration = ReadOwnership( );
        if ( registration != WindowsStartupRegistration.Registered )
        {
            return registration;
        }

        try
        {
            if ( !NativeFiles.Exists( _installation.Launcher ) )
            {
                return WindowsStartupRegistration.MissingLauncher;
            }

            _installation.RequireStartupLauncher( );
            return WindowsStartupRegistration.Registered;
        }
        catch ( Exception error ) when ( error is IOException or InvalidDataException or UnauthorizedAccessException )
        {
            return WindowsStartupRegistration.BrokenInstallation;
        }
    }

    /// <summary>Registers this installation's shortcut.</summary>
    public WindowsStartupRegistration Enable( )
    {
        using var directory = NativeFiles.OpenDirectory( _directory );
        if ( WindowsShortcutRemoval.IsDeletePending( ShortcutPath ) )
        {
            return WindowsStartupRegistration.RemovalPending;
        }

        var status = ReadOwnership( );
        if ( status == WindowsStartupRegistration.Collision )
        {
            throw Collision( );
        }

        _installation.RequireStartupLauncher( );
        if ( status == WindowsStartupRegistration.Absent )
        {
            PublishShortcut( WindowsShellShortcut.Write( Expected ) );
            status = WindowsStartupRegistration.Registered;
        }

        return status;
    }

    /// <summary>Removes this installation's shortcut.</summary>
    public WindowsStartupRegistration Disable( )
    {
        using var directory = NativeFiles.OpenDirectory( _directory );

        return RemoveOwn( );
    }

    private void PublishShortcut( byte[] bytes )
    {
        // Stage beside Startup on the same volume. Pin the private directory through the rename into Startup.
        var parent = Path.GetDirectoryName( _directory );
        if ( parent is null )
        {
            throw new IOException( "The Windows Startup folder has no parent directory." );
        }

        var staging = Path.Combine( parent, $".wayscriber-startup-{Guid.NewGuid( ):N}" );
        var tree = new WindowsInstallTree( );
        WindowsInstallTree.DirectoryIdentity? identity = null;
        try
        {
            using var privateStaging = NativeFiles.PinWindowsProfile( staging );
            using var stagingDirectory = tree.OpenPrivateDirectory( staging );
            identity = WindowsInstallTree.Identity( stagingDirectory );
            var staged = Path.Combine( staging, ShortcutName );
            try
            {
                _files.WriteNewFile( staged, stream => stream.Write( bytes ) );
                tree.RequirePrivateFile( staged );
                _files.Move( staged, ShortcutPath, false );
            }
            finally
            {
                _files.Delete( staged );
            }
        }
        finally
        {
            if ( identity is { } owned )
            {
                RemoveStagingDirectory( staging, owned );
            }
        }
    }

    private static void RemoveStagingDirectory( string path, WindowsInstallTree.DirectoryIdentity identity )
    {
        try
        {
            using var directory = WindowsShortcutRemoval.Open( path );
            if ( directory is not null && WindowsInstallTree.Identity( directory ) == identity )
            {
                _ = WindowsShortcutRemoval.Remove( directory );
            }
        }
        catch ( IOException )
        {
            // Publication is complete. An inaccessible or non-empty staging directory can be left in place.
        }
    }

    private WindowsStartupRegistration RemoveOwn( )
    {
        if ( WindowsShortcutRemoval.IsDeletePending( ShortcutPath ) )
        {
            return WindowsStartupRegistration.RemovalPending;
        }

        if ( !NativeFiles.Exists( ShortcutPath ) )
        {
            return WindowsStartupRegistration.Absent;
        }

        var removal = RemoveOwned( );
        if ( removal == ShortcutRemoval.Foreign )
        {
            throw Collision( );
        }

        return removal == ShortcutRemoval.DeleteOnClose && WindowsShortcutRemoval.IsDeletePending( ShortcutPath, justRequested: true )
            ? WindowsStartupRegistration.RemovalPending
            : WindowsStartupRegistration.Absent;
    }

    /// <summary>
    /// Removes this installation's shortcut when its contents are exactly what this installation writes. The handle holds the file against
    /// writes and replacement from the check until the removal.
    /// </summary>
    private ShortcutRemoval RemoveOwned( )
    {
        using var handle = WindowsShortcutRemoval.Open( ShortcutPath );
        if ( handle is null )
        {
            return ShortcutRemoval.Absent;
        }

        if ( NativeFiles.Identity( handle ) is not { Size: > 0 and <= WindowsShellShortcut.MaximumBytes } identity )
        {
            return ShortcutRemoval.Foreign;
        }

        var bytes = new byte[( int ) identity.Size];
        using var stream = new FileStream( handle, FileAccess.Read );
        stream.ReadExactly( bytes );
        if ( !Owned( bytes ) )
        {
            return ShortcutRemoval.Foreign;
        }

        return WindowsShortcutRemoval.Remove( handle ) ? ShortcutRemoval.Released : ShortcutRemoval.DeleteOnClose;
    }

    private WindowsStartupRegistration ReadOwnership( )
    {
        if ( !NativeFiles.Exists( ShortcutPath ) )
        {
            return WindowsStartupRegistration.Absent;
        }

        if ( NativeFiles.Identity( ShortcutPath ) is not { Size: > 0 and <= WindowsShellShortcut.MaximumBytes } ||
             !Owned( NativeFiles.ReadRegular( ShortcutPath, WindowsShellShortcut.MaximumBytes ) ) )
        {
            return WindowsStartupRegistration.Collision;
        }

        return WindowsStartupRegistration.Registered;
    }

    private ShellShortcut Expected => new( _installation.Launcher, BackgroundArgument, _installation.Root, OwnershipDescription );

    private bool Owned( byte[] bytes ) => Read( bytes )?.Matches( Expected ) == true;

    private static ShellShortcut? Read( byte[] bytes )
    {
        try
        {
            return WindowsShellShortcut.Read( bytes );
        }
        catch ( Exception error ) when ( error is COMException or InvalidDataException or ArgumentException )
        {
            return null;
        }
    }

    private IOException Collision( ) =>
        new( $"A different entry already uses {ShortcutPath}. Move it first to use {BuildInfo.ProductName} sign-in startup." );

    private enum ShortcutRemoval
    {
        Absent,
        Foreign,
        Released,
        DeleteOnClose
    }

    private const string ShortcutName = $"{BuildInfo.ProductName}.lnk";

    internal const string BackgroundArgument = "--background";

    private const string OwnershipDescription = $"{BuildInfo.ProductName} managed sign-in shortcut";
}
