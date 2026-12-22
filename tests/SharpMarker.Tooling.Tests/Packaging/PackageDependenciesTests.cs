using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class PackageDependenciesTests
{
    private static readonly ElfNeeds App = new( ["libm.so.6", "libc.so.6", "ld-linux-x86-64.so.2"],
        [new VersionNeed( "libm.so.6", "GLIBC_2.29" ), new VersionNeed( "libc.so.6", "GLIBC_2.34" )] );

    private static readonly ElfNeeds Skia = ElfNeeds.Parse( ElfNeedsTests.SkiaOutput );

    [Fact]
    public void DebianDependsOnGlibcAtTheNeededVersionTheLinkedLibrariesAndTheLoadedOnes( )
    {
        var relations = PackageDependencies.Debian( [App, Skia] );

        Assert.Equal(
        [
            "libc6 (>= 2.34)", "libfontconfig1", "libstdc++6", "libwayland-client0", "libxkbcommon0", "libssl3t64 | libssl3",
            "libicu74 | libicu76 | libicu78 | libicu72", "libice6", "libsm6", "libx11-6", "libxcursor1", "libxext6", "libxfixes3", "libxi6", "libxrandr2",
            "wl-clipboard", "hicolor-icon-theme"
        ], relations.Depends );

        Assert.Equal( ["xwayland", "libgtk-3-0t64 | libgtk-3-0", "xdg-utils", "libnotify-bin", "tesseract-ocr"], relations.Recommends );
        Assert.Equal( ["tesseract-ocr-eng", "ffmpeg", "gpu-screen-recorder", "poppler-utils", "fonts-noto-cjk"], relations.Suggests );
    }

    [Theory]
    [InlineData( "ubuntu", "ubuntu:24.04", "libicu74" )]
    [InlineData( "debian-13", "debian:13", "libicu76" )]
    [InlineData( "ubuntu-26.04", "ubuntu:26.04", "libicu78" )]
    public void EachTestedDebianReleaseCanInstallItsOwnIcu( string distribution, string release, string icu )
    {
        var tested = PackageInstallTest.Distributions.Single( candidate => candidate.Name == distribution );
        var relation = PackageDependencies.Debian( [App, Skia] ).Depends.Single( name => name.StartsWith( "libicu", StringComparison.Ordinal ) );

        Assert.EndsWith( release, tested.Upstream, StringComparison.Ordinal );
        Assert.Equal( "deb", tested.Kind );
        Assert.Contains( icu, relation.Split( " | " ) );
    }

    [Fact]
    public void RpmUsesFedorasNamesAndAVersionedGlibc( )
    {
        var relations = PackageDependencies.Rpm( [App, Skia] );

        Assert.Equal( "glibc >= 2.34", relations.Depends[0] );
        Assert.Contains( "fontconfig", relations.Depends );
        Assert.Contains( "libstdc++", relations.Depends );
        Assert.Contains( "openssl-libs", relations.Depends );
        Assert.Contains( "libX11", relations.Depends );
        Assert.Contains( "xorg-x11-server-Xwayland", relations.Recommends );
        Assert.Contains( "google-noto-sans-cjk-fonts", relations.Suggests );
        Assert.DoesNotContain( relations.Depends, name => name.Contains( '|', StringComparison.Ordinal ) );
    }

    [Fact]
    public void AnUnknownLinkedLibraryStopsThePackageBuild( )
    {
        var unexpected = new ElfNeeds( ["libc.so.6", "libgtk-4.so.1"], [] );

        var error = Assert.Throws<InvalidDataException>( ( ) => PackageDependencies.Debian( [unexpected] ) );

        Assert.Equal( ["libgtk-4.so.1"], PackageDependencies.Unknown( [unexpected] ) );
        Assert.Contains( "libgtk-4.so.1", error.Message );
    }

    [Fact]
    public void AReleaseMayNotNeedANewerGlibcThanUbuntu2404s( )
    {
        var host = new ElfNeeds( ["libm.so.6"], [new VersionNeed( "libm.so.6", "GLIBC_2.43" )] );
        var runner = new ElfNeeds( ["libm.so.6"], [new VersionNeed( "libm.so.6", "GLIBC_2.39" )] );

        Assert.Equal( "2.39", PackageDependencies.MaximumGlibc );
        Assert.Null( PackageDependencies.GlibcProblem( [runner, Skia] ) );
        Assert.StartsWith( "The binaries need glibc 2.43, newer than the release floor 2.39", PackageDependencies.GlibcProblem( [host] ) );
    }

    [Fact]
    public void TheDefaultIdentityHasNoRelationToTheRustWayscriberPackages( )
    {
        var names = PackageDependencies.Linked
            .Concat( PackageDependencies.Required )
            .Concat( PackageDependencies.Recommended )
            .Concat( PackageDependencies.Suggested )
            .SelectMany( row => new[] { row.Debian, row.Rpm } );

        Assert.DoesNotContain( names, PackageIdentity.IsWayscriberName );
        Assert.Equal( ["wayscriber-configurator"], DebianPackage.ConfiguratorNames( PackagingFixtures.Default ) );
        Assert.Equal( ["wayscriber-configurator"], DebianPackage.ConfiguratorNames( PackagingFixtures.Wayscriber ) );
    }
}
