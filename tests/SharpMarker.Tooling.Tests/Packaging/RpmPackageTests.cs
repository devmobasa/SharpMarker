using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class RpmPackageTests
{
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task TheSpecDeclaresItsOwnDependenciesAndObsoletesTheConfiguratorPackage( )
    {
        using var folder = new Workspace( );
        var input = await DebianPackageTests.Input( folder, PackagingFixtures.Wayscriber );

        var spec = new RpmPackage( input, 1 ).Spec( );

        Assert.StartsWith( "Name: wayscriber\nVersion: 1.2.3\nRelease: 1\nSummary: Screen annotation for Wayland compositors\nLicense: MIT\n", spec );
        Assert.Contains( "\nAutoReqProv: no\nRequires: libwayland-client\nRequires: libxkbcommon\n", spec );
        Assert.Contains( "\nRecommends: xorg-x11-server-Xwayland\n", spec );
        Assert.Contains( "\nProvides: wayscriber-configurator = 1.2.3-1\nObsoletes: wayscriber-configurator < 1.2.3-1\n", spec );
        Assert.Equal( "wayscriber-1.2.3-1.x86_64.rpm", new RpmPackage( input, 1 ).FileName );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ThePackageOwnsItsFoldersButNotTheSystemsOnes( )
    {
        using var folder = new Workspace( );
        var input = await DebianPackageTests.Input( folder, PackagingFixtures.Default );

        var files = new RpmPackage( input, 1 )
            .Spec( )
            .Split( "%defattr(-,root,root,-)\n" )[1]
            .Split( '\n', StringSplitOptions.RemoveEmptyEntries );

        Assert.Contains( "%dir /usr/lib/wayscriber", files );
        Assert.Contains( "%dir /usr/lib/wayscriber/configurator", files );
        Assert.Contains( "%dir /usr/share/icons/hicolor/19x19/status", files );
        Assert.Contains( "/usr/bin/wayscriber", files );
        Assert.Contains( "/usr/lib/wayscriber/.wayscriber-files.json", files );
        Assert.DoesNotContain( "%dir /usr/bin", files );
        Assert.DoesNotContain( "%dir /usr/share/icons/hicolor", files );
        Assert.DoesNotContain( "%dir /usr/lib/systemd/user", files );
    }

    [Fact]
    public async Task RpmbuildBuildsAVersion4PackageFromTheArchive( )
    {
        Assert.SkipWhen( !PackagingTools.Exist( RpmPackage.Builder ), "rpmbuild is not installed; the RPM build is skipped explicitly." );
        using var folder = new Workspace( );
        var archive = await PackagingFixtures.BuildArchive( folder, PackagingFixtures.Default );
        var output = Path.GetDirectoryName( archive )!;
        var identity = PackagingFixtures.WriteIdentity( folder, PackagingFixtures.Default );

        var exit = await PackagingTools.Package( ToolOperation.Rpm, "--identity", identity, "--version", "1.2.3", "--output", output );

        var rpm = Path.Combine( output, "wayscriber-1.2.3-1.x86_64.rpm" );
        var header = await PackagingTools.Output( "rpm", "-qp", "--queryformat", "%{NAME} %{VERSION}-%{RELEASE} %{ARCH}\n", rpm );
        var provides = await PackagingTools.Output( "rpm", "-qp", "--provides", rpm );
        var listed = await PackagingTools.Output( "rpm", "-qp", "--list", rpm );
        var magic = File.ReadAllBytes( rpm )[..5];
        var manifest = ReleaseManifest.Load( Path.Combine( output, "manifest.json" ) );

        Assert.Equal( 0, exit );
        Assert.Equal( "wayscriber 1.2.3-1 x86_64\n", header );
        Assert.Contains( "wayscriber-configurator = 1.2.3-1", provides );
        Assert.DoesNotContain( "libSkiaSharp", provides );
        Assert.Contains( "/usr/bin/wayscriber-configurator\n", listed );
        Assert.DoesNotContain( "/usr/lib/.build-id", listed );
        Assert.Equal( [0xed, 0xab, 0xee, 0xdb, 0x03], magic );
        Assert.Equal( ReleaseChecksums.Hash( rpm ), manifest.Find( "rpm", "x86_64" ).Sha256 );
    }
}
