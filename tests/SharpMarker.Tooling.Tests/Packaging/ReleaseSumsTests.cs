using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

/// <summary>SHA256SUMS covers exactly one release's files from every platform, after checking each against its own checksum.</summary>
public sealed class ReleaseSumsTests
{
    private static readonly PackageIdentity Identity = PackagingFixtures.Wayscriber;

    private const string Version = PackagingFixtures.Version;

    [Fact]
    public void EveryFileOfTheReleaseIsListedOnceInNameOrder( )
    {
        using var folder = new Workspace( );
        WriteRelease( folder, notarized: true );

        var path = ReleaseSums.Write( folder.Root, Identity, Version );

        var listed = File.ReadAllLines( path );
        string[] names =
        [
            "Wayscriber-v1.2.3-macos-arm64.zip", "Wayscriber-v1.2.3-macos-arm64.zip.sha256", "checksums.txt", "manifest.json",
            "wayscriber-1.2.3-1.x86_64.rpm", "wayscriber-v1.2.3-linux-x86_64.tar.gz", "wayscriber-v1.2.3-windows-x64-setup.exe",
            "wayscriber-v1.2.3-windows-x64-setup.exe.sha256", "wayscriber-v1.2.3-windows-x64.zip",
            "wayscriber-v1.2.3-windows-x64.zip.sha256", "wayscriber_1.2.3-1_amd64.deb"
        ];
        Assert.Equal( names, listed.Select( line => line[66..] ) );
        Assert.All( listed, line => Assert.Equal( ReleaseChecksums.Hash( Path.Combine( folder.Root, line[66..] ) ), line[..64] ) );
        Assert.Equal( listed, File.ReadAllLines( ReleaseSums.Write( folder.Root, Identity, Version ) ) );
    }

    [Fact]
    public void AnUnsignedMacArchiveTakesThePlaceOfTheNotarizedOne( )
    {
        using var folder = new Workspace( );
        WriteRelease( folder, notarized: false );

        Assert.Empty( ReleaseSums.Problems( folder.Root, Identity, Version ) );
    }

    [Fact]
    public void AnUnknownMissingOrChangedFileIsRefused( )
    {
        using var folder = new Workspace( );
        WriteRelease( folder, notarized: true );
        folder.Write( "notes.txt", "stray" );
        folder.Write( "Wayscriber-v1.2.3-macos-arm64-unsigned.zip", "second macOS archive" );
        File.Delete( Path.Combine( folder.Root, "wayscriber-v1.2.3-windows-x64-setup.exe.sha256" ) );
        File.Delete( Path.Combine( folder.Root, "wayscriber-v1.2.3-windows-x64.zip.sha256" ) );
        File.AppendAllText( Path.Combine( folder.Root, "wayscriber_1.2.3-1_amd64.deb" ), "changed" );
        Directory.CreateDirectory( Path.Combine( folder.Root, "launcher" ) );

        string[] expected =
        [
            "launcher is a folder; a release publishes files only",
            "A release has one macOS archive, Wayscriber-v1.2.3-macos-arm64.zip or Wayscriber-v1.2.3-macos-arm64-unsigned.zip; this folder has 2",
            "wayscriber_1.2.3-1_amd64.deb differs from the checksum checksums.txt lists",
            "notes.txt is not one of wayscriber 1.2.3's files",
            "Wayscriber-v1.2.3-macos-arm64-unsigned.zip.sha256 is missing",
            "wayscriber-v1.2.3-windows-x64-setup.exe.sha256 is missing",
            "wayscriber-v1.2.3-windows-x64.zip.sha256 is missing"
        ];
        Assert.Equal( expected, ReleaseSums.Problems( folder.Root, Identity, Version ) );
        Assert.Throws<InvalidDataException>( ( ) => ReleaseSums.Write( folder.Root, Identity, Version ) );
        Assert.False( File.Exists( Path.Combine( folder.Root, ReleaseSums.FileName ) ) );
    }

    [Fact]
    public void AnArchiveOrInstallerWhoseChecksumFileDiffersIsRefused( )
    {
        using var folder = new Workspace( );
        WriteRelease( folder, notarized: true );
        folder.Write( "wayscriber-v1.2.3-windows-x64.zip.sha256", ReleaseAssets.ChecksumLine( new string( '0', 64 ), "wayscriber-v1.2.3-windows-x64.zip" ) );
        folder.Write( "wayscriber-v1.2.3-windows-x64-setup.exe.sha256",
            ReleaseAssets.ChecksumLine( new string( '0', 64 ), "wayscriber-v1.2.3-windows-x64-setup.exe" ) );

        string[] expected =
        [
            "wayscriber-v1.2.3-windows-x64-setup.exe.sha256 does not hold wayscriber-v1.2.3-windows-x64-setup.exe's checksum",
            "wayscriber-v1.2.3-windows-x64.zip.sha256 does not hold wayscriber-v1.2.3-windows-x64.zip's checksum"
        ];
        Assert.Equal( expected, ReleaseSums.Problems( folder.Root, Identity, Version ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task TheCommandWritesTheSumsIntoTheReleaseFolder( )
    {
        using var folder = new Workspace( );
        var release = Directory.CreateDirectory( Path.Combine( folder.Root, "dist" ) ).FullName;
        WriteRelease( folder, notarized: true, "dist/" );
        var identity = PackagingFixtures.WriteIdentity( folder, Identity );

        var result = await ToolCliTests.Run( "package", "sums", "--identity", identity, "--version", Version, "--input", release );

        Assert.True( result.ExitCode == 0, result.Error );
        Assert.Equal( 11, File.ReadAllLines( Path.Combine( release, "SHA256SUMS" ) ).Length );
    }

    /// <summary>One release's files: the Linux files and their listing, and each archive with its SHA-256 file.</summary>
    internal static void WriteRelease( Workspace folder, bool notarized, string prefix = "" )
    {
        string[] linux = ["wayscriber-v1.2.3-linux-x86_64.tar.gz", "wayscriber_1.2.3-1_amd64.deb", "wayscriber-1.2.3-1.x86_64.rpm", "manifest.json"];
        var listing = linux.Select( name => ReleaseAssets.ChecksumLine( ReleaseChecksums.Hash( folder.Write( prefix + name, name ) ), name ) );
        folder.Write( prefix + "checksums.txt", string.Concat( listing ) );

        string[] downloads =
        [
            ReleaseAssets.WindowsInstaller( Identity, Version ),
            ReleaseAssets.WindowsArchive( Identity, Version ),
            ReleaseAssets.MacArchive( Version, notarized )
        ];
        foreach ( var archive in downloads )
        {
            var hash = ReleaseChecksums.Hash( folder.Write( prefix + archive, archive ) );
            folder.Write( prefix + archive + ReleaseAssets.ChecksumSuffix, ReleaseAssets.ChecksumLine( hash, archive ) );
        }
    }
}
