using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.WindowsLauncher;

/// <summary>A stable launcher and a single atomically published pointer to an immutable self-contained app and companion.</summary>
[SupportedOSPlatform( "windows" )]
public sealed class WindowsPreviewInstallation
{
    private readonly FileOperations _files;

    public WindowsPreviewInstallation( string root ) : this( root, FileOperations.Durable )
    {
    }

    internal WindowsPreviewInstallation( string root, FileOperations files )
    {
        Root = NativeFiles.ResolvePath( Path.GetFullPath( root ) );
        _files = files;
    }

    public static string DefaultRoot
    {
        get
        {
            var local = LocalAppData;

            return local.Length > 0 ? WindowsPreviewLayout.DefaultRoot( local ) :
                throw new DirectoryNotFoundException( "Windows Local AppData is unavailable for the per-user installation." );
        }
    }

    /// <summary>The current user's Local AppData folder, or empty when Windows has none for this process.</summary>
    internal static string LocalAppData => Environment.GetFolderPath( Environment.SpecialFolder.LocalApplicationData );

    public string Root { get; }

    public string Launcher => Path.Combine( Root, WindowsPreviewLayout.LauncherFile );

    private string Pointer => Path.Combine( Root, PointerFile );

    private string Bundles => Path.Combine( Root, BundleFolder );

    public string Install( string publishedBundle )
    {
        var source = NativeFiles.ResolvePath( Path.GetFullPath( publishedBundle ) );
        if ( IsInside( Root, source ) || IsInside( source, Root ) )
        {
            throw new ArgumentException( "Choose a published bundle outside the installation and its parent tree." );
        }

        using var sourcePin = NativeFiles.OpenDirectory( source );
        var inventory = WindowsPreviewBundle.Verify( source );
        var launcher = PublishedLauncher( source );
        if ( !NativeFiles.Exists( Launcher ) )
        {
            WindowsSingleFileLauncher.Require( launcher );
        }

        using var installPin = NativeFiles.PinWindowsProfile( Root );
        var tree = new WindowsInstallTree( );
        using var rootPin = tree.OpenPrivateDirectory( Root );
        using var ownership = AcquireInstallLock( );
        using var bundles = NativeFiles.PinWindowsProfile( Bundles );
        using var bundlesPin = tree.OpenPrivateDirectory( Bundles );
        var current = ReadPointer( tree );
        VerifyPreviousBundles( current, tree );
        EnsureLauncher( launcher, tree );

        return InstallVersion( source, inventory, current, tree );
    }

    /// <summary>Seals a staged release before the publisher exposes it.</summary>
    public static void SealPublishedBundle( string stage )
    {
        var source = NativeFiles.ResolvePath( Path.GetFullPath( stage ) );
        using var pin = NativeFiles.OpenDirectory( source );
        WindowsSingleFileLauncher.Require( PublishedLauncher( source ) );
        WindowsPreviewBundle.AddInventory( source, WindowsPreviewBundle.Verify( source ) );
    }

    private string InstallVersion( string source, byte[] inventory, BundlePointer? current, WindowsInstallTree tree )
    {
        var id = Guid.NewGuid( );
        var version = Bundle( id );
        WindowsInstallTree.CreateVersion( version );
        WindowsInstallTree.DirectoryIdentity? reserved = null;
        try
        {
            using var pin = tree.OpenPrivateDirectory( version );
            reserved = WindowsInstallTree.Identity( pin );
            CopyBundle( source, version );
            var copied = WindowsPreviewBundle.Verify( version, tree );
            if ( !copied.AsSpan( ).SequenceEqual( inventory ) )
            {
                throw new IOException( $"The published {BuildInfo.ProductName} bundle changed while it was being copied." );
            }

            WindowsPreviewBundle.AddInventory( version, copied );
            SetPointer( new( id, current?.Active ), replace: current is not null );

            return version;
        }
        catch
        {
            if ( reserved is { } identity )
            {
                RemoveUnpublished( id, identity, tree );
            }

            throw;
        }
    }

    private void VerifyPreviousBundles( BundlePointer? current, WindowsInstallTree tree )
    {
        foreach ( var id in new[] { current?.Active, current?.Previous } )
        {
            if ( id is { } previous && NativeFiles.Exists( Bundle( previous ) ) )
            {
                _ = WindowsPreviewBundle.Verify( Bundle( previous ), tree );
            }
        }
    }

    private void EnsureLauncher( string publishedLauncher, WindowsInstallTree tree )
    {
        if ( NativeFiles.Exists( Launcher ) )
        {
            tree.RequirePrivateFile( Launcher );
            WindowsSingleFileLauncher.Require( Launcher );
            return;
        }

        var staged = Path.Combine( Root, $"{Guid.NewGuid( ):N}.launcher.tmp" );
        try
        {
            _files.WriteNewFile( staged, stream => CopyFile( publishedLauncher, stream ) );
            WindowsSingleFileLauncher.Require( staged );
            _files.Move( staged, Launcher, false );
        }
        finally
        {
            _files.Delete( staged );
        }
    }

    private void RemoveUnpublished( Guid id, WindowsInstallTree.DirectoryIdentity identity, WindowsInstallTree tree )
    {
        try
        {
            var current = ReadPointer( tree );
            if ( current?.Active == id || current?.Previous == id )
            {
                return;
            }

            var version = Bundle( id );
            using ( var pin = tree.OpenPrivateDirectory( version ) )
            {
                if ( WindowsInstallTree.Identity( pin ) != identity )
                {
                    return;
                }
            }

            Directory.Delete( version, recursive: true );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or InvalidDataException )
        {
            // Leave ambiguous or inaccessible material outside the active pointer, and report the original install error.
        }
    }

    public string Rollback( )
    {
        var tree = new WindowsInstallTree( );
        using var root = tree.OpenPrivateDirectory( Root );
        using var ownership = AcquireInstallLock( );
        using var bundles = tree.OpenPrivateDirectory( Bundles );
        var current = ReadPointer( tree );
        if ( current?.Previous is not { } previous )
        {
            throw new IOException( $"No previous {BuildInfo.ProductName} bundle is recorded." );
        }

        var target = Bundle( previous );
        tree.RequirePrivateFile( Launcher );
        WindowsSingleFileLauncher.Require( Launcher );
        _ = WindowsPreviewBundle.Verify( target, tree );
        SetPointer( new( previous, current.Active ), replace: true );

        return target;
    }

    public string ActiveBundle( )
    {
        var tree = new WindowsInstallTree( );
        using var root = tree.OpenPrivateDirectory( Root );
        var current = ReadPointer( tree );
        if ( current is null )
        {
            throw new IOException( $"Install a published {BuildInfo.ProductName} bundle before starting the launcher." );
        }

        tree.RequirePrivateFile( Launcher );
        using var bundles = tree.OpenPrivateDirectory( Bundles );
        var path = Bundle( current.Active );
        _ = WindowsPreviewBundle.Verify( path, tree );

        return path;
    }

    internal void RequireStartupLauncher( )
    {
        _ = ActiveBundle( );
        WindowsSingleFileLauncher.Require( Launcher );
    }

    internal ProcessStartInfo ChildStartInfo( IEnumerable<string> arguments )
    {
        var bundle = ActiveBundle( );
        var start = new ProcessStartInfo( Path.Combine( bundle, WindowsPreviewLayout.PreviewFile ) )
        {
            WorkingDirectory = Environment.CurrentDirectory,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach ( var argument in arguments )
        {
            start.ArgumentList.Add( argument );
        }

        return start;
    }

    private IDisposable AcquireInstallLock( ) => _files.TryLock( Path.Combine( Root, InstallLease ) ) ??
        throw new IOException( $"Another {BuildInfo.ProductName} installation is in progress. Try again after it finishes." );

    private BundlePointer? ReadPointer( WindowsInstallTree tree )
    {
        if ( !NativeFiles.Exists( Pointer ) )
        {
            return null;
        }

        tree.RequirePrivateFile( Pointer );
        var bytes = NativeFiles.ReadRegular( Pointer, MaximumPointerBytes );
        var parts = Encoding.UTF8.GetString( bytes ).Split( '\n' );
        if ( parts is not [PointerVersion, var activeId, var previousId, ""] || !Guid.TryParseExact( activeId, "N", out var active ) ||
             active == Guid.Empty )
        {
            throw new InvalidDataException( $"The {BuildInfo.ProductName} bundle pointer is invalid." );
        }

        if ( previousId.Length == 0 )
        {
            return new( active, null );
        }

        if ( !Guid.TryParseExact( previousId, "N", out var previous ) || previous == Guid.Empty || previous == active )
        {
            throw new InvalidDataException( $"The previous {BuildInfo.ProductName} bundle pointer is invalid." );
        }

        return new( active, previous );
    }

    private void SetPointer( BundlePointer pointer, bool replace )
    {
        var bytes = Encoding.UTF8.GetBytes( $"{PointerVersion}\n{pointer.Active:N}\n{pointer.Previous:N}\n" );
        _files.Publish( Pointer, bytes, replace );
    }

    private string Bundle( Guid id ) => Path.Combine( Bundles, id.ToString( "N" ) );

    private static bool IsInside( string path, string parent )
    {
        var prefix = Path.TrimEndingDirectorySeparator( parent ) + Path.DirectorySeparatorChar;

        return string.Equals( Path.TrimEndingDirectorySeparator( path ), Path.TrimEndingDirectorySeparator( parent ),
                   StringComparison.OrdinalIgnoreCase ) || path.StartsWith( prefix, StringComparison.OrdinalIgnoreCase );
    }

    private static string PublishedLauncher( string root ) => Path.Combine( root, WindowsPreviewLayout.LauncherFolder, WindowsPreviewLayout.LauncherFile );

    private void CopyBundle( string source, string destination, bool topLevel = true )
    {
        using var admitted = NativeFiles.OpenDirectory( source );
        foreach ( var path in Directory.EnumerateFiles( source ) )
        {
            _files.WriteNewFile( Path.Combine( destination, Path.GetFileName( path ) ), stream => CopyFile( path, stream ) );
        }

        foreach ( var directory in Directory.EnumerateDirectories( source ) )
        {
            var name = Path.GetFileName( directory );
            if ( topLevel && name.Equals( WindowsPreviewLayout.LauncherFolder, StringComparison.OrdinalIgnoreCase ) )
            {
                continue;
            }

            var target = Directory.CreateDirectory( Path.Combine( destination, name ) ).FullName;
            CopyBundle( directory, target, topLevel: false );
        }
    }

    private static void CopyFile( string source, Stream destination )
    {
        using var handle = NativeFiles.OpenRegular( source );
        using var input = new FileStream( handle, FileAccess.Read );
        input.CopyTo( destination );
    }

    private sealed record BundlePointer( Guid Active, Guid? Previous );

    internal const string PointerFile = "active-bundle";

    private const string PointerVersion = "wayscriber-windows-preview-1";

    private const string BundleFolder = "bundles";

    private const string InstallLease = "install.lock";

    private const int MaximumPointerBytes = 256;

}
