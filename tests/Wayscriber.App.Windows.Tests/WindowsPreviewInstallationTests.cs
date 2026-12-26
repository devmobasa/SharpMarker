using System.Reflection.PortableExecutable;
using System.Security.AccessControl;
using System.Security.Principal;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.WindowsLauncher;

namespace Wayscriber.App.Windows.Tests;

public sealed class WindowsPreviewInstallationTests
{
    [Fact]
    public void InstallUpgradeAndRollbackKeepTheMatchingCompanionWithEachVersion( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "The Windows installation uses ordinary local NTFS storage." );
        using var fixture = new InstallationFixture( );
        var original = fixture.Installation.Install( fixture.Bundle( "first" ) );
        var launcher = fixture.Installation.Launcher;
        Assert.True( File.Exists( launcher ) );
        Assert.Equal( original, fixture.Installation.ActiveBundle( ) );
        var launcherIdentity = NativeFiles.Identity( launcher );
        var onPath = Path.Combine( fixture.Installation.Root, "bin", "wayscriber.exe" );
        var consoleIdentity = NativeFiles.Identity( onPath );
        AssertConsoleTarget( onPath, original );
        CheckPayload( original, "first" );

        var update = fixture.Installation.Install( fixture.Bundle( "second" ) );
        Assert.NotEqual( original, update );
        Assert.Equal( launcher, fixture.Installation.Launcher );
        Assert.Equal( launcherIdentity, NativeFiles.Identity( launcher ) );
        Assert.Equal( update, fixture.Installation.ActiveBundle( ) );
        Assert.Equal( consoleIdentity, NativeFiles.Identity( onPath ) );
        AssertConsoleTarget( onPath, update );
        CheckPayload( update, "second" );
        CheckPayload( original, "first" );

        Assert.Equal( original, fixture.Installation.Rollback( ) );
        Assert.Equal( original, fixture.Installation.ActiveBundle( ) );
        Assert.Equal( consoleIdentity, NativeFiles.Identity( onPath ) );
        AssertConsoleTarget( onPath, original );
        CheckPayload( original, "first" );

        string[] arguments = ["--background", "--profile", "profile with spaces", "--trace", "frames.csv"];
        var start = fixture.Installation.ChildStartInfo( arguments );
        Assert.Equal( Path.Combine( original, PreviewExecutable ), start.FileName );
        Assert.Equal( Environment.CurrentDirectory, start.WorkingDirectory );
        Assert.True( start.CreateNoWindow );
        Assert.False( start.UseShellExecute );
        Assert.Equal( arguments, start.ArgumentList );
    }

    [Fact]
    public void FailedUpgradeKeepsThePreviousPointerAndSupportsExplicitRollback( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "The Windows installation uses ordinary local NTFS storage." );
        using var fixture = new InstallationFixture( );
        var first = fixture.Installation.Install( fixture.Bundle( "first" ) );
        var second = fixture.Installation.Install( fixture.Bundle( "second" ) );
        var pointer = Path.Combine( fixture.Installation.Root, WindowsBundlePath.PointerFile );
        var before = File.ReadAllBytes( pointer );
        var launcher = NativeFiles.Identity( fixture.Installation.Launcher );
        var sibling = Directory.CreateDirectory( Path.Combine( Path.GetDirectoryName( first )!, Guid.NewGuid( ).ToString( "N" ) ) ).FullName;
        var directories = Directory.GetDirectories( Path.GetDirectoryName( first )! ).Order( ).ToArray( );
        var durable = FileOperations.Durable;
        var interrupted = new WindowsPreviewInstallation( fixture.Installation.Root, durable with
        {
            Move = ( source, destination, replace ) =>
            {
                if ( destination == pointer )
                {
                    throw new IOException( "Interrupted before publication." );
                }

                durable.Move( source, destination, replace );
            }
        } );

        Assert.Throws<IOException>( ( ) => interrupted.Install( fixture.Bundle( "third" ) ) );
        Assert.Equal( before, File.ReadAllBytes( pointer ) );
        Assert.Equal( launcher, NativeFiles.Identity( fixture.Installation.Launcher ) );
        Assert.Equal( directories, Directory.GetDirectories( Path.GetDirectoryName( first )! ).Order( ) );
        Assert.True( Directory.Exists( sibling ) );
        Assert.Equal( second, fixture.Installation.ActiveBundle( ) );
        Assert.Equal( first, fixture.Installation.Rollback( ) );
    }

    [Fact]
    public void AnIncompleteBundleCannotBeActivatedOrInstalled( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "The Windows installation uses ordinary local NTFS storage." );
        using var fixture = new InstallationFixture( );
        var broken = fixture.Bundle( "missing-companion" );
        File.Delete( Path.Combine( broken, CompanionExecutable ) );
        Assert.Throws<IOException>( ( ) => fixture.Installation.Install( broken ) );
        Assert.False( Directory.Exists( fixture.Installation.Root ) );

        var original = fixture.Installation.Install( fixture.Bundle( "first" ) );
        var active = fixture.Installation.Install( fixture.Bundle( "second" ) );
        File.Delete( Path.Combine( active, CompanionExecutable ) );
        Assert.Throws<IOException>( ( ) => fixture.Installation.ActiveBundle( ) );
        Assert.Equal( original, fixture.Installation.Rollback( ) );
    }

    [Fact]
    public void MissingRuntimeFilesAndChangesToAPublishedInventoryAreRejected( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "The Windows installation uses ordinary local NTFS storage." );
        using var fixture = new InstallationFixture( );
        var incomplete = fixture.Bundle( "missing-host-policy" );
        File.Delete( Path.Combine( incomplete, "companion", "hostpolicy.dll" ) );
        Assert.Throws<IOException>( ( ) => fixture.Installation.Install( incomplete ) );

        var changed = fixture.Bundle( "sealed" );
        WindowsPreviewInstallation.SealPublishedBundle( changed );
        Assert.True( File.Exists( Path.Combine( changed, WindowsPreviewBundle.ManifestFile ) ) );
        File.Delete( Path.Combine( changed, "companion", "sample dependency.dll" ) );
        Assert.Throws<InvalidDataException>( ( ) => fixture.Installation.Install( changed ) );
        Assert.False( Directory.Exists( fixture.Installation.Root ) );
    }

    [Fact]
    public void AFrameworkDependentGuiImageCannotBecomeTheStableLauncher( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "The Windows installation uses ordinary local NTFS storage." );
        using var fixture = new InstallationFixture( );
        var bad = fixture.Bundle( "plain-gui", includeBundledLauncher: false );
        Assert.Throws<IOException>( ( ) => fixture.Installation.Install( bad ) );
        Assert.False( Directory.Exists( fixture.Installation.Root ) );

        var first = fixture.Installation.Install( fixture.Bundle( "first" ) );
        var bootstrap = NativeFiles.Identity( fixture.Installation.Launcher );
        var second = fixture.Installation.Install( bad );
        Assert.NotEqual( first, second );
        Assert.Equal( bootstrap, NativeFiles.Identity( fixture.Installation.Launcher ) );
        Assert.Equal( second, fixture.Installation.ActiveBundle( ) );
    }

    [Theory]
    [InlineData( "bundles" )]
    [InlineData( "version" )]
    [InlineData( "companion" )]
    [InlineData( "runtime-file" )]
    public void AnotherUsersWriteAccessBlocksLaunchAndUpgrade( string entry )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "The Windows installation uses ordinary local NTFS storage." );
        using var fixture = new InstallationFixture( );
        var installed = fixture.Installation.Install( fixture.Bundle( "first" ) );
        FileSystemInfo target = entry switch
        {
            "bundles" => new DirectoryInfo( Path.GetDirectoryName( installed )! ),
            "version" => new DirectoryInfo( installed ),
            "companion" => new DirectoryInfo( Path.Combine( installed, "companion" ) ),
            _ => new FileInfo( Path.Combine( installed, "companion", "hostpolicy.dll" ) )
        };

        var extra = new FileSystemAccessRule( new SecurityIdentifier( WellKnownSidType.WorldSid, null ),
            FileSystemRights.Write, AccessControlType.Allow );
        if ( target is DirectoryInfo folder )
        {
            var access = folder.GetAccessControl( AccessControlSections.Access );
            access.AddAccessRule( extra );
            folder.SetAccessControl( access );
        }
        else if ( target is FileInfo file )
        {
            var access = file.GetAccessControl( AccessControlSections.Access );
            access.AddAccessRule( extra );
            file.SetAccessControl( access );
        }

        Assert.Throws<UnauthorizedAccessException>( ( ) => fixture.Installation.ChildStartInfo( [] ) );
        Assert.Throws<UnauthorizedAccessException>( ( ) => fixture.Installation.Install( fixture.Bundle( "second" ) ) );
    }

    [Fact]
    public void ATraversalPointerAndAnOverlappingInstallSourceAreRejected( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "The Windows installation uses ordinary local NTFS storage." );
        using var fixture = new InstallationFixture( );
        var source = fixture.Bundle( "source" );
        var unsafeInstall = new WindowsPreviewInstallation( Path.Combine( source, "installation" ) );
        Assert.Throws<ArgumentException>( ( ) => unsafeInstall.Install( source ) );
        Assert.False( Directory.Exists( unsafeInstall.Root ) );

        fixture.Installation.Install( source );
        var pointer = Path.Combine( fixture.Installation.Root, WindowsBundlePath.PointerFile );
        File.WriteAllText( pointer, "wayscriber-windows-preview-1\n..\\..\\outside\n\n" );
        Assert.Throws<InvalidDataException>( ( ) => fixture.Installation.ActiveBundle( ) );
    }

    [Theory]
    [InlineData( WindowsPreviewLayout.LegacyPreviewApp, WindowsPreviewLayout.LegacyCompanionApp )]
    [InlineData( WindowsPreviewLayout.FormerPreviewApp, WindowsPreviewLayout.LegacyCompanionApp )]
    public void UpgradingFromALegacyInstalledBundleSupportsActiveBundleAndRollback( string legacyPreviewApp, string legacyCompanionApp )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "The Windows installation uses ordinary local NTFS storage." );
        using var fixture = new InstallationFixture( );
        var legacySource = fixture.Bundle( "legacy-source", appName: legacyPreviewApp, companionName: legacyCompanionApp );
        Assert.Throws<IOException>( ( ) => fixture.Installation.Install( legacySource ) );
        Assert.False( Directory.Exists( fixture.Installation.Root ) );

        var legacyCompanionSource = fixture.Bundle( "legacy-companion-source", companionName: legacyCompanionApp );
        Assert.Throws<IOException>( ( ) => fixture.Installation.Install( legacyCompanionSource ) );
        Assert.False( Directory.Exists( fixture.Installation.Root ) );

        var legacy = fixture.Installation.Install( fixture.Bundle( "first" ) );
        ConvertToLegacyInstalledBundle( legacy, legacyPreviewApp, legacyCompanionApp );
        Assert.Equal( legacy, fixture.Installation.ActiveBundle( ) );
        CheckPayload( legacy, "first" );

        var updated = fixture.Installation.Install( fixture.Bundle( "second" ) );
        Assert.NotEqual( legacy, updated );
        Assert.Equal( updated, fixture.Installation.ActiveBundle( ) );
        CheckPayload( updated, "second" );

        Assert.Equal( legacy, fixture.Installation.Rollback( ) );
        Assert.Equal( legacy, fixture.Installation.ActiveBundle( ) );
        CheckPayload( legacy, "first" );
    }

    private static void ConvertToLegacyInstalledBundle( string bundle, string legacyPreviewApp, string legacyCompanionApp )
    {
        string[] suffixes = [".dll", ".deps.json", ".runtimeconfig.json"];
        foreach ( var suffix in suffixes )
        {
            var current = Path.Combine( bundle, WindowsPreviewLayout.PreviewApp + suffix );
            var legacy = Path.Combine( bundle, legacyPreviewApp + suffix );
            File.Move( current, legacy );

            var currentCompanion = Path.Combine( bundle, "companion", ConfiguratorProfileNames.Executable + suffix );
            var legacyCompanion = Path.Combine( bundle, "companion", legacyCompanionApp + suffix );
            File.Move( currentCompanion, legacyCompanion );
        }

        var manifest = Path.Combine( bundle, WindowsPreviewBundle.ManifestFile );
        RewriteLegacyManifest( manifest, legacyPreviewApp, legacyCompanionApp );
    }

    private static void RewriteLegacyManifest( string manifest, string legacyPreviewApp, string legacyCompanionApp )
    {
        var lines = File.ReadAllLines( manifest );
        var entries = RenameManifestEntries( lines, legacyPreviewApp, legacyCompanionApp );

        File.WriteAllText( manifest, string.Join( '\n', new[] { lines[0] }.Concat( entries ) ) + "\n" );
    }

    private static IOrderedEnumerable<string> RenameManifestEntries( string[] lines, string legacyPreviewApp, string legacyCompanionApp ) => lines
        .Skip( 1 )
        .Select( line => line
            .Replace( WindowsPreviewLayout.PreviewApp, legacyPreviewApp, StringComparison.Ordinal )
            .Replace( ConfiguratorProfileNames.Executable, legacyCompanionApp, StringComparison.Ordinal ) )
        .OrderBy( line => line.Split( '\t' )[1], StringComparer.Ordinal );

    private static void CheckPayload( string bundle, string version )
    {
        Assert.Equal( version, File.ReadAllText( Path.Combine( bundle, PreviewExecutable ) ) );
        Assert.Equal( version, File.ReadAllText( Path.Combine( bundle, CompanionExecutable ) ) );
    }

    private static void AssertConsoleTarget( string command, string bundle )
    {
        var root = Directory.GetParent( command )!.Parent!.FullName;
        var installation = new WindowsPreviewInstallation( root );
        string[] arguments = ["--profile", "profile with spaces", "--version"];

        var start = installation.ChildStartInfo( arguments, console: true );

        Assert.Equal( command, installation.ConsoleLauncher );
        Assert.Equal( Path.Combine( bundle, PreviewExecutable ), start.FileName );
        Assert.Equal( arguments, start.ArgumentList );
        Assert.False( start.CreateNoWindow );
        Assert.False( start.RedirectStandardOutput );
        Assert.False( start.RedirectStandardError );
    }

    private const string PreviewExecutable = "wayscriber.exe";

    private const string CompanionExecutable = "companion/wayscriber-configurator.exe";

    internal sealed class InstallationFixture : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "wayscriber-installation-" );

        internal WindowsPreviewInstallation Installation => new( Path.Combine( _root.FullName, "stable" ) );

        internal string Bundle( string version, bool includeBundledLauncher = true, string? appName = null, string? companionName = null )
        {
            var app = appName ?? WindowsPreviewLayout.PreviewApp;
            var companion = companionName ?? ConfiguratorProfileNames.Executable;
            var directory = Directory.CreateDirectory( Path.Combine( _root.FullName, version ) ).FullName;
            var launcher = Directory.CreateDirectory( Path.Combine( directory, "launcher" ) ).FullName;
            Directory.CreateDirectory( Path.Combine( directory, "companion" ) );
            foreach ( var file in Payload )
            {
                var name = file
                    .Replace( WindowsPreviewLayout.PreviewApp, app, StringComparison.Ordinal )
                    .Replace( ConfiguratorProfileNames.Executable, companion, StringComparison.Ordinal );
                File.WriteAllText( Path.Combine( directory, name ), version );
            }

            var executable = Path.Combine( launcher, WindowsPreviewLayout.LauncherFile );
            File.Copy( typeof( WindowsPreviewInstallation ).Assembly.Location, executable );
            if ( includeBundledLauncher )
            {
                AddTestBundle( executable, version, "Wayscriber" );
            }

            var bin = Directory.CreateDirectory( Path.Combine( launcher, "bin" ) ).FullName;
            var console = Path.Combine( bin, "wayscriber.exe" );
            File.Copy( typeof( WindowsPreviewInstallation ).Assembly.Location, console );
            AddTestBundle( console, version, "Wayscriber.Console", Subsystem.WindowsCui );

            return directory;
        }

        private static void AddTestBundle( string executable, string version, string app, Subsystem subsystem = Subsystem.WindowsGui )
        {
            using var stream = new FileStream( executable, FileMode.Open, FileAccess.ReadWrite );
            using var pe = new PEReader( stream, PEStreamOptions.LeaveOpen );
            var imageEnd = pe.PEHeaders.SectionHeaders.Max( section => section.PointerToRawData + section.SizeOfRawData );
            var marker = Convert.FromHexString( "8B1202B96A612038727B930214D7A03213F5B9E6EFAE3318EE3B2DCE24B36AAE" );
            string[] entries = [$"{app}.dll", $"{app}.deps.json", $"{app}.runtimeconfig.json", "System.Private.CoreLib.dll"];
            var header = imageEnd + entries.Length;

            using var writer = new BinaryWriter( stream );
            stream.Position = pe.PEHeaders.PEHeaderStartOffset + SubsystemOffset;
            writer.Write( ( ushort ) subsystem );
            stream.Position = imageEnd - marker.Length - sizeof( long );
            writer.Write( ( long ) header );
            writer.Write( marker );
            foreach ( var _ in entries )
            {
                writer.Write( ( byte ) version[0] );
            }

            writer.Write( 6u );
            writer.Write( 0u );
            writer.Write( entries.Length );
            writer.Write( "fixture" );
            writer.Write( new byte[5 * sizeof( long )] );
            for ( var i = 0; i < entries.Length; i++ )
            {
                writer.Write( ( long ) imageEnd + i );
                writer.Write( 1L );
                writer.Write( 0L );
                writer.Write( ( byte ) 1 );
                writer.Write( entries[i] );
            }
        }

        public void Dispose( ) => _root.Delete( recursive: true );

        private const int SubsystemOffset = 68;

        private static readonly string[] Payload =
        [
            PreviewExecutable, "Wayscriber.App.Windows.deps.json", "Wayscriber.App.Windows.runtimeconfig.json",
            "Wayscriber.App.Windows.dll", "coreclr.dll", "clrjit.dll", "hostfxr.dll", "hostpolicy.dll", "System.Private.CoreLib.dll",
            "Avalonia.dll", "Avalonia.Win32.dll", CompanionExecutable, "companion/Wayscriber.Configurator.deps.json",
            "companion/Wayscriber.Configurator.runtimeconfig.json", "companion/Wayscriber.Configurator.dll", "companion/coreclr.dll",
            "companion/clrjit.dll", "companion/hostfxr.dll", "companion/hostpolicy.dll", "companion/System.Private.CoreLib.dll",
            "companion/Avalonia.dll", "companion/Avalonia.Win32.dll", "companion/sample dependency.dll"
        ];
    }
}
