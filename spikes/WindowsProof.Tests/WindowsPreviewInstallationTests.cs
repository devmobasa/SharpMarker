using System.Reflection.PortableExecutable;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using SharpMarker.Config.Storage;
using SharpMarker.WindowsLauncher;

namespace SharpMarker.WindowsProof.Tests;

[SupportedOSPlatform( "windows" )]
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
        CheckPayload( original, "first" );

        var update = fixture.Installation.Install( fixture.Bundle( "second" ) );
        Assert.NotEqual( original, update );
        Assert.Equal( launcher, fixture.Installation.Launcher );
        Assert.Equal( launcherIdentity, NativeFiles.Identity( launcher ) );
        Assert.Equal( update, fixture.Installation.ActiveBundle( ) );
        CheckPayload( update, "second" );
        CheckPayload( original, "first" );

        Assert.Equal( original, fixture.Installation.Rollback( ) );
        Assert.Equal( original, fixture.Installation.ActiveBundle( ) );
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
        var pointer = Path.Combine( fixture.Installation.Root, WindowsPreviewInstallation.PointerFile );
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
        var pointer = Path.Combine( fixture.Installation.Root, WindowsPreviewInstallation.PointerFile );
        File.WriteAllText( pointer, "wayscriber-windows-preview-1\n..\\..\\outside\n\n" );
        Assert.Throws<InvalidDataException>( ( ) => fixture.Installation.ActiveBundle( ) );
    }

    private static void CheckPayload( string bundle, string version )
    {
        Assert.Equal( version, File.ReadAllText( Path.Combine( bundle, PreviewExecutable ) ) );
        Assert.Equal( version, File.ReadAllText( Path.Combine( bundle, CompanionExecutable ) ) );
    }

    private const string PreviewExecutable = "wayscriber.exe";

    private const string CompanionExecutable = "companion/wayscriber-configurator.exe";

    internal sealed class InstallationFixture : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "wayscriber-installation-" );

        internal WindowsPreviewInstallation Installation => new( Path.Combine( _root.FullName, "stable" ) );

        internal string Bundle( string version, bool includeBundledLauncher = true )
        {
            var directory = Directory.CreateDirectory( Path.Combine( _root.FullName, version ) ).FullName;
            var launcher = Directory.CreateDirectory( Path.Combine( directory, "launcher" ) ).FullName;
            Directory.CreateDirectory( Path.Combine( directory, "companion" ) );
            foreach ( var file in Payload )
            {
                File.WriteAllText( Path.Combine( directory, file ), version );
            }

            var executable = Path.Combine( launcher, WindowsPreviewLayout.LauncherFile );
            File.Copy( typeof( WindowsPreviewInstallation ).Assembly.Location, executable );
            if ( includeBundledLauncher )
            {
                AddTestBundle( executable, version );
            }

            return directory;
        }

        private static void AddTestBundle( string executable, string version )
        {
            using var stream = new FileStream( executable, FileMode.Open, FileAccess.ReadWrite );
            using var pe = new PEReader( stream, PEStreamOptions.LeaveOpen );
            var imageEnd = pe.PEHeaders.SectionHeaders.Max( section => section.PointerToRawData + section.SizeOfRawData );
            var marker = Convert.FromHexString( "8B1202B96A612038727B930214D7A03213F5B9E6EFAE3318EE3B2DCE24B36AAE" );
            var header = imageEnd + LauncherEntries.Length;
            stream.Position = imageEnd - marker.Length - sizeof( long );
            using var writer = new BinaryWriter( stream );
            writer.Write( ( long ) header );
            writer.Write( marker );
            foreach ( var _ in LauncherEntries )
            {
                writer.Write( ( byte ) version[0] );
            }

            writer.Write( 6u );
            writer.Write( 0u );
            writer.Write( LauncherEntries.Length );
            writer.Write( "fixture" );
            writer.Write( new byte[5 * sizeof( long )] );
            for ( var i = 0; i < LauncherEntries.Length; i++ )
            {
                writer.Write( ( long ) imageEnd + i );
                writer.Write( 1L );
                writer.Write( 0L );
                writer.Write( ( byte ) 1 );
                writer.Write( LauncherEntries[i] );
            }
        }

        public void Dispose( ) => _root.Delete( recursive: true );

        private static readonly string[] LauncherEntries =
        [
            "Wayscriber.dll", "Wayscriber.deps.json", "Wayscriber.runtimeconfig.json", "System.Private.CoreLib.dll"
        ];

        private static readonly string[] Payload =
        [
            PreviewExecutable, "SharpMarker.WindowsProof.deps.json", "SharpMarker.WindowsProof.runtimeconfig.json",
            "SharpMarker.WindowsProof.dll", "coreclr.dll", "clrjit.dll", "hostfxr.dll", "hostpolicy.dll", "System.Private.CoreLib.dll",
            "Avalonia.dll", "Avalonia.Win32.dll", CompanionExecutable, "companion/SharpMarker.Configurator.deps.json",
            "companion/SharpMarker.Configurator.runtimeconfig.json", "companion/SharpMarker.Configurator.dll", "companion/coreclr.dll",
            "companion/clrjit.dll", "companion/hostfxr.dll", "companion/hostpolicy.dll", "companion/System.Private.CoreLib.dll",
            "companion/Avalonia.dll", "companion/Avalonia.Win32.dll", "companion/sample dependency.dll"
        ];
    }
}
