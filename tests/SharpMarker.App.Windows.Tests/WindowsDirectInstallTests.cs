using System.Buffers.Binary;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using SharpMarker.Config.Storage;
using SharpMarker.WindowsLauncher;

namespace SharpMarker.App.Windows.Tests;

public sealed class WindowsDirectInstallTests
{
    [Fact]
    public void ApplicationIconContainsAllRequiredPngSizes( )
    {
        var path = Path.Combine( RepositoryRoot( ), "packaging", "icons", "application.ico" );
        var bytes = File.ReadAllBytes( path );
        int[] expectedSizes = [16, 24, 32, 48, 64, 128, 256];
        byte[] pngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

        Assert.True( bytes.Length >= 6 );
        Assert.Equal( ( ushort ) 0, BinaryPrimitives.ReadUInt16LittleEndian( bytes.AsSpan( 0, 2 ) ) );
        Assert.Equal( ( ushort ) 1, BinaryPrimitives.ReadUInt16LittleEndian( bytes.AsSpan( 2, 2 ) ) );
        Assert.Equal( ( ushort ) expectedSizes.Length, BinaryPrimitives.ReadUInt16LittleEndian( bytes.AsSpan( 4, 2 ) ) );

        var expectedOffset = 6 + (16 * expectedSizes.Length);
        for ( var i = 0; i < expectedSizes.Length; i++ )
        {
            var entry = bytes.AsSpan( 6 + (i * 16), 16 );
            var size = expectedSizes[i];
            var encodedSize = size == 256 ? ( byte ) 0 : ( byte ) size;
            var length = BinaryPrimitives.ReadUInt32LittleEndian( entry.Slice( 8, 4 ) );
            var offset = BinaryPrimitives.ReadUInt32LittleEndian( entry.Slice( 12, 4 ) );

            Assert.Equal( encodedSize, entry[0] );
            Assert.Equal( encodedSize, entry[1] );
            Assert.Equal( ( byte ) 0, entry[2] );
            Assert.Equal( ( byte ) 0, entry[3] );
            Assert.Equal( ( ushort ) 1, BinaryPrimitives.ReadUInt16LittleEndian( entry.Slice( 4, 2 ) ) );
            Assert.Equal( ( ushort ) 32, BinaryPrimitives.ReadUInt16LittleEndian( entry.Slice( 6, 2 ) ) );
            Assert.Equal( ( uint ) expectedOffset, offset );
            Assert.True( offset + length <= bytes.Length );

            var payload = bytes.AsSpan( ( int ) offset, ( int ) length );
            Assert.True( payload.Length >= 24 );
            Assert.True( payload[..8].SequenceEqual( pngSignature ) );
            Assert.Equal( size, BinaryPrimitives.ReadInt32BigEndian( payload.Slice( 16, 4 ) ) );
            Assert.Equal( size, BinaryPrimitives.ReadInt32BigEndian( payload.Slice( 20, 4 ) ) );

            expectedOffset += ( int ) length;
        }

        Assert.Equal( bytes.Length, expectedOffset );
    }

    [Fact]
    [SupportedOSPlatform( "windows" )]
    public void DirectInstallResolvesGuiAndConsoleLaunchersAndDefersToActiveBundle( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "The Windows installation uses ordinary local NTFS storage." );
        using var fixture = new WindowsPreviewInstallationTests.InstallationFixture( );
        var installation = fixture.Installation;
        var direct = StageDirectInstall( fixture, installation.Root, "direct" );
        string[] arguments = ["--profile", "profile with spaces", "--version"];

        var active = installation.ActiveBundle( );
        var gui = installation.ChildStartInfo( arguments );
        var console = installation.ChildStartInfo( arguments, console: true );

        Assert.Equal( direct, active );
        Assert.Equal( Path.Combine( direct, "wayscriber.exe" ), gui.FileName );
        Assert.True( gui.CreateNoWindow );
        Assert.Equal( Path.Combine( direct, "wayscriber.exe" ), console.FileName );
        Assert.False( console.CreateNoWindow );
        Assert.Equal( arguments, console.ArgumentList );

        var pointerBundle = installation.Install( fixture.Bundle( "pointer" ) );
        Assert.Equal( pointerBundle, installation.ActiveBundle( ) );
    }

    [Fact]
    [SupportedOSPlatform( "windows" )]
    public void DirectInstallRejectsMissingManifestTamperedInventoryAndMissingBundle( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "The Windows installation uses ordinary local NTFS storage." );
        using var fixture = new WindowsPreviewInstallationTests.InstallationFixture( );
        var installation = fixture.Installation;
        using ( NativeFiles.PinWindowsProfile( installation.Root ) )
        {
        }

        var missing = Assert.Throws<IOException>( ( ) => new WindowsPreviewInstallation( installation.Root ).ActiveBundle( ) );
        Assert.Equal( "Install a published Wayscriber bundle before starting the launcher.", missing.Message );

        var direct = StageDirectInstall( fixture, installation.Root, "direct" );
        var manifest = Path.Combine( direct, WindowsPreviewBundle.ManifestFile );
        var saved = File.ReadAllBytes( manifest );

        File.Delete( manifest );
        Assert.Throws<IOException>( ( ) => installation.ActiveBundle( ) );

        File.WriteAllBytes( manifest, saved );
        File.AppendAllText( Path.Combine( direct, "companion", "sample dependency.dll" ), "tampered" );
        Assert.Throws<InvalidDataException>( ( ) => installation.ActiveBundle( ) );
    }

    [Theory]
    [SupportedOSPlatform( "windows" )]
    [InlineData( "app" )]
    [InlineData( "companion" )]
    [InlineData( "runtime-file" )]
    [InlineData( "launcher" )]
    public void DirectInstallRejectsNonPrivateAclOnPayloadOrLauncher( string entry )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "The Windows installation uses ordinary local NTFS storage." );
        using var fixture = new WindowsPreviewInstallationTests.InstallationFixture( );
        var installation = fixture.Installation;
        var direct = StageDirectInstall( fixture, installation.Root, "direct" );
        Assert.NotNull( installation.ChildStartInfo( [] ) );

        FileSystemInfo target = entry switch
        {
            "app" => new DirectoryInfo( direct ),
            "companion" => new DirectoryInfo( Path.Combine( direct, "companion" ) ),
            "runtime-file" => new FileInfo( Path.Combine( direct, "companion", "hostpolicy.dll" ) ),
            _ => new FileInfo( installation.Launcher )
        };

        var extra = new FileSystemAccessRule( new SecurityIdentifier( WellKnownSidType.WorldSid, null ), FileSystemRights.Write, AccessControlType.Allow );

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

        Assert.Throws<UnauthorizedAccessException>( ( ) => installation.ChildStartInfo( [] ) );
    }

    [SupportedOSPlatform( "windows" )]
    private static string StageDirectInstall( WindowsPreviewInstallationTests.InstallationFixture fixture, string root, string version )
    {
        var source = fixture.Bundle( version );
        WindowsPreviewInstallation.SealPublishedBundle( source );

        using var rootPin = NativeFiles.PinWindowsProfile( root );
        File.Copy( Path.Combine( source, "launcher", WindowsPreviewLayout.LauncherFile ), Path.Combine( root, WindowsPreviewLayout.LauncherFile ) );

        var bin = Directory.CreateDirectory( Path.Combine( root, WindowsBundlePath.ConsoleFolder ) ).FullName;
        File.Copy( Path.Combine( source, "launcher", "bin", "wayscriber.exe" ), Path.Combine( bin, "wayscriber.exe" ) );

        var direct = WindowsBundlePath.DirectBundle( root );
        CopyDirectoryExcludingLauncher( source, direct, topLevel: true );

        return direct;
    }

    private static void CopyDirectoryExcludingLauncher( string source, string destination, bool topLevel )
    {
        Directory.CreateDirectory( destination );
        foreach ( var file in Directory.EnumerateFiles( source ) )
        {
            File.Copy( file, Path.Combine( destination, Path.GetFileName( file ) ) );
        }

        foreach ( var directory in Directory.EnumerateDirectories( source ) )
        {
            var name = Path.GetFileName( directory );
            if ( topLevel && name.Equals( WindowsPreviewLayout.LauncherFolder, StringComparison.OrdinalIgnoreCase ) )
            {
                continue;
            }

            CopyDirectoryExcludingLauncher( directory, Path.Combine( destination, name ), topLevel: false );
        }
    }

    private static string RepositoryRoot( )
    {
        var directory = new DirectoryInfo( AppContext.BaseDirectory );
        while ( directory is not null )
        {
            if ( File.Exists( Path.Combine( directory.FullName, "SharpMarker.slnx" ) ) )
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException( "Could not locate repository root containing SharpMarker.slnx." );
    }
}
