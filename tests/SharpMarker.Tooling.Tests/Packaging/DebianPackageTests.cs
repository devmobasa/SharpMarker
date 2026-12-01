using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class DebianPackageTests
{
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task TheControlFileNamesTheIdentityItsRelationsAndTheConfiguratorItReplaces( )
    {
        using var folder = new Workspace( );
        var input = await Input( folder, PackagingFixtures.Wayscriber );

        var control = new DebianPackage( input, 2 ).Control( );

        Assert.StartsWith( "Package: wayscriber\nVersion: 1.2.3-2\nArchitecture: amd64\nMaintainer: devmobasa\nInstalled-Size: ", control );
        Assert.Contains( "\nDepends: libwayland-client0, libxkbcommon0, ", control );
        Assert.Contains( "\nRecommends: xwayland, libgtk-3-0t64 | libgtk-3-0, xdg-utils, libnotify-bin, tesseract-ocr\n", control );
        Assert.Contains( "\nProvides: wayscriber-configurator\nConflicts: wayscriber-configurator\nReplaces: wayscriber-configurator\n", control );
        Assert.Contains( "\nHomepage: https://wayscriber.com\nDescription: Screen annotation for Wayland compositors\n Wayscriber draws", control );
        Assert.Equal( "wayscriber_1.2.3-2_amd64.deb", new DebianPackage( input, 2 ).FileName );
    }

    [Fact]
    public async Task DpkgBuildsThePackageFromTheArchiveAndItIsListedBesideIt( )
    {
        Assert.SkipWhen( !PackagingTools.Exist( DebianPackage.Builder ), "dpkg-deb is not installed; the Debian package build is skipped explicitly." );
        using var folder = new Workspace( );
        var archive = await PackagingFixtures.BuildArchive( folder, PackagingFixtures.Default );
        var output = Path.GetDirectoryName( archive )!;
        var identity = PackagingFixtures.WriteIdentity( folder, PackagingFixtures.Default );

        var exit = await PackagingTools.Package( ToolOperation.Deb, "--identity", identity, "--version", "1.2.3", "--output", output );

        var deb = Path.Combine( output, "wayscriber_1.2.3-1_amd64.deb" );
        var fields = await PackagingTools.Output( "dpkg-deb", "--field", deb, "Package", "Version", "Provides" );
        var contents = await PackagingTools.Output( "dpkg-deb", "--contents", deb );
        var manifest = ReleaseManifest.Load( Path.Combine( output, "manifest.json" ) );
        var checksums = ReleaseChecksums.Load( Path.Combine( output, "checksums.txt" ) );

        Assert.Equal( 0, exit );
        Assert.Equal( "Package: wayscriber\nVersion: 1.2.3-1\nProvides: wayscriber-configurator\n", fields );
        Assert.Contains( "root/root", contents );
        Assert.Contains( "./usr/bin/wayscriber -> ../lib/wayscriber/wayscriber", contents );
        Assert.Contains( "./usr/lib/systemd/user/wayscriber.service", contents );
        Assert.Contains( "./usr/share/icons/hicolor/scalable/apps/wayscriber.svg", contents );
        Assert.Equal( ReleaseChecksums.Hash( deb ), manifest.Find( "deb", "x86_64" ).Sha256 );
        Assert.Equal( ReleaseChecksums.Hash( deb ), checksums.Require( Path.GetFileName( deb ) ) );
        Assert.False( Directory.EnumerateDirectories( output, ".*" ).Any( ), "The work folder is removed." );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AnArchiveThatDiffersFromItsChecksumIsNotPackaged( )
    {
        using var folder = new Workspace( );
        var archive = await PackagingFixtures.BuildArchive( folder, PackagingFixtures.Default );
        File.AppendAllText( archive, "tampered" );

        var error = await Assert.ThrowsAsync<InvalidDataException>( ( ) => PackageInput.Open( PackagingFixtures.Default, PackagingFixtures.Version, archive,
            ReleaseChecksums.Load( Path.Combine( Path.GetDirectoryName( archive )!, "checksums.txt" ) ), Path.Combine( folder.Root, "work" ) ) );

        Assert.Contains( "but checksums.txt lists", error.Message );
    }

    /// <summary>The unpacked <c>/usr</c> tree of a fixture archive for <paramref name="identity"/>.</summary>
    internal static async Task<PackageInput> Input( Workspace folder, PackageIdentity identity )
    {
        var archive = await PackagingFixtures.BuildArchive( folder, identity );
        var checksums = ReleaseChecksums.Load( Path.Combine( Path.GetDirectoryName( archive )!, "checksums.txt" ) );

        return await PackageInput.Open( identity, PackagingFixtures.Version, archive, checksums, Path.Combine( folder.Root, "work" ) );
    }
}
