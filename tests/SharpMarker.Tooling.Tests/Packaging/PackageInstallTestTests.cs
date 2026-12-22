using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class PackageInstallTestTests
{
    private static readonly ReleaseSource Source = new( PackagingFixtures.Commit, "v1.2.3", Development: false );

    [Fact]
    public void TheCheckScriptReadsTheIdentitysNamesAndTheReleasesFilesOfItsKind( )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.Wayscriber;
        var archive = folder.Write( "wayscriber-v1.2.3-linux-x86_64.tar.gz", "archive" );
        var rpm = folder.Write( "wayscriber-1.2.3-1.x86_64.rpm", "rpm" );
        ReleaseManifest.Record( folder.Root, identity, PackagingFixtures.Version, Source, archive, "archive", "x86_64" );
        var manifest = ReleaseManifest.Record( folder.Root, identity, PackagingFixtures.Version, Source, rpm, "rpm", "x86_64" );

        var fedora = PackageInstallTest.Distributions.Single( distribution => distribution.Name == "fedora" );
        var environment = PackageInstallTest.CheckEnvironment( manifest, fedora );

        Assert.Equal( "rpm", environment["KIND"] );
        Assert.Equal( "wayscriber-1.2.3-1.x86_64.rpm", environment["PACKAGE_FILE"] );
        Assert.DoesNotContain( "wayscriber-v1.2.3-linux-x86_64.tar.gz", environment.Values );
        Assert.Equal( "wayscriber-configurator", environment["CONFIGURATOR"] );
        Assert.Equal( "wayscriber-configurator", environment["CONFIGURATOR_ICON"] );
        Assert.Equal( "wayscriber.service", environment["SERVICE"] );
        Assert.Contains( "libwayland-client.so.0", environment["LIBRARIES"].Split( ' ' ) );
        Assert.Equal( "wl-copy", environment["PROGRAMS"] );
        Assert.StartsWith( "xorg-x11-server-Xwayland, gtk3, ", environment["RELATIONS"] );
    }

    [Fact]
    public void ContainersAndImagesCarryTheNamesTheMachineReservesForThem( )
    {
        Assert.All( PackageInstallTest.Distributions, distribution =>
            Assert.StartsWith( "localhost/sharpmarker-compositor-pkg-", distribution.Image, StringComparison.Ordinal ) );

        Assert.Equal( "sm-compositor-pkg-", PackageInstallTest.ContainerPrefix );
        Assert.Equal( ["ubuntu", "debian-13", "ubuntu-26.04", "fedora"], PackageInstallTest.Distributions.Select( distribution => distribution.Name ) );
        Assert.Equal( ["deb", "deb", "deb", "rpm"], PackageInstallTest.Distributions.Select( distribution => distribution.Kind ) );
        Assert.True( File.Exists( Path.Combine( Workspace.Repository, PackageInstallTest.CheckScript ) ) );
    }
}
