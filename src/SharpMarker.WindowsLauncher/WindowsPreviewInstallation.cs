using System.Diagnostics;
using System.Reflection.PortableExecutable;
using System.Runtime.Versioning;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Foundation;

namespace SharpMarker.WindowsLauncher;

/// <summary>A stable launcher and a single atomically published pointer to an immutable self-contained app and companion.</summary>
[SupportedOSPlatform( OsPlatformNames.Windows )]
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

    public string ConsoleLauncher => WindowsBundlePath.Console( Root );

    private string Pointer => Path.Combine( Root, WindowsBundlePath.PointerFile );

    private string Bundles => WindowsBundlePath.Bundles( Root );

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
        var consoleLauncher = PublishedConsole( source );
        if ( !NativeFiles.Exists( Launcher ) )
        {
            WindowsSingleFileLauncher.Require( launcher );
        }

        if ( !NativeFiles.Exists( ConsoleLauncher ) )
        {
            WindowsSingleFileLauncher.Require( consoleLauncher, Subsystem.WindowsCui );
        }

        using var installPin = NativeFiles.PinWindowsProfile( Root );
        var tree = new WindowsInstallTree( );
        using var rootPin = tree.OpenPrivateDirectory( Root );
        using var ownership = AcquireInstallLock( );
        using var bundles = NativeFiles.PinWindowsProfile( Bundles );
        using var bundlesPin = tree.OpenPrivateDirectory( Bundles );
        var current = ReadPointer( tree );
        VerifyPreviousBundles( current, tree );
        EnsureLauncher( launcher, Launcher, Subsystem.WindowsGui, tree );

        var console = Path.GetDirectoryName( ConsoleLauncher )!;
        using var consoleFolder = NativeFiles.PinWindowsProfile( console );
        using var consolePin = tree.OpenPrivateDirectory( console );
        EnsureLauncher( consoleLauncher, ConsoleLauncher, Subsystem.WindowsCui, tree );

        return InstallVersion( source, inventory, current, tree );
    }

    /// <summary>Seals a staged release before the publisher exposes it.</summary>
    public static void SealPublishedBundle( string stage )
    {
        var source = NativeFiles.ResolvePath( Path.GetFullPath( stage ) );
        using var pin = NativeFiles.OpenDirectory( source );
        WindowsSingleFileLauncher.Require( PublishedLauncher( source ) );
        WindowsSingleFileLauncher.Require( PublishedConsole( source ), Subsystem.WindowsCui );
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

    private void EnsureLauncher( string source, string destination, Subsystem subsystem, WindowsInstallTree tree )
    {
        if ( NativeFiles.Exists( destination ) )
        {
            tree.RequirePrivateFile( destination );
            WindowsSingleFileLauncher.Require( destination, subsystem );

            return;
        }

        var staged = Path.Combine( Path.GetDirectoryName( destination )!, $"{Guid.NewGuid( ):N}.launcher.tmp" );
        try
        {
            _files.WriteNewFile( staged, stream => CopyFile( source, stream ) );
            WindowsSingleFileLauncher.Require( staged, subsystem );
            _files.Move( staged, destination, false );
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
            return ActiveDirectBundle( tree );
        }

        tree.RequirePrivateFile( Launcher );
        using var bundles = tree.OpenPrivateDirectory( Bundles );
        var path = Bundle( current.Active );
        _ = WindowsPreviewBundle.Verify( path, tree );

        return path;
    }

    private string ActiveDirectBundle( WindowsInstallTree tree )
    {
        var direct = WindowsBundlePath.DirectBundle( Root );
        if ( !NativeFiles.Exists( Path.Combine( direct, WindowsPreviewLayout.PreviewFile ) ) )
        {
            throw new IOException( $"Install a published {BuildInfo.ProductName} bundle before starting the launcher." );
        }

        tree.RequirePrivateFile( Launcher );
        _ = WindowsPreviewBundle.Verify( direct, tree, requireManifest: true );

        return direct;
    }

    internal void RequireStartupLauncher( )
    {
        _ = ActiveBundle( );
        WindowsSingleFileLauncher.Require( Launcher );
    }

    internal ProcessStartInfo ChildStartInfo( IEnumerable<string> arguments, bool console = false )
    {
        var bundle = ActiveBundle( );
        var start = new ProcessStartInfo( Path.Combine( bundle, WindowsPreviewLayout.PreviewFile ) )
        {
            WorkingDirectory = Environment.CurrentDirectory,
            UseShellExecute = false,
            CreateNoWindow = !console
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
        var (active, previous) = WindowsBundlePath.ReadPointer( Pointer );

        return new( active, previous );
    }

    private void SetPointer( BundlePointer pointer, bool replace )
    {
        var bytes = WindowsBundlePath.EncodePointer( pointer.Active, pointer.Previous );
        _files.Publish( Pointer, bytes, replace );
    }

    private string Bundle( Guid id ) => WindowsBundlePath.Version( Root, id );

    private static bool IsInside( string path, string parent )
    {
        var prefix = Path.TrimEndingDirectorySeparator( parent ) + Path.DirectorySeparatorChar;

        return string.Equals( Path.TrimEndingDirectorySeparator( path ), Path.TrimEndingDirectorySeparator( parent ),
                   StringComparison.OrdinalIgnoreCase ) || path.StartsWith( prefix, StringComparison.OrdinalIgnoreCase );
    }

    private static string PublishedLauncher( string root ) => Path.Combine( root, WindowsPreviewLayout.LauncherFolder, WindowsPreviewLayout.LauncherFile );

    private static string PublishedConsole( string root ) => WindowsBundlePath.Console( Path.Combine( root, WindowsPreviewLayout.LauncherFolder ) );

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

    private const string InstallLease = "install.lock";

}
