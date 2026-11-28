using System.Text.RegularExpressions;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class AurRecipeTests
{
    private const string X86 = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private const string Arm = "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";

    private static readonly string Downloads = PackagingFixtures.Default.Releases + "/download";

    private static readonly Regex Relation = new( "^\\t(provides|conflicts|replaces) = (.*)$", RegexOptions.Multiline );

    // The committed recipe may be the unpinned template or pinned to a published release; either way it is the identity's rendering.
    [Fact]
    public void TheCommittedRecipeIsTheDefaultIdentitysRendering( )
    {
        var folder = Path.Combine( Workspace.Repository, "packaging", "aur", "wayscriber-bin" );
        var buildFile = File.ReadAllText( Path.Combine( folder, "PKGBUILD" ) );
        var sourceInfo = File.ReadAllText( Path.Combine( folder, ".SRCINFO" ) );

        var recipe = AurRecipe.Parse( PackagingFixtures.Default, buildFile );

        Assert.Empty( recipe.Problems( buildFile, sourceInfo ) );
    }

    [Fact]
    public void TheUnpinnedTemplateLeavesItsChecksumsToTheRelease( )
    {
        var recipe = AurRecipe.Unpinned( PackagingFixtures.Default, PackagingFixtures.Version );

        Assert.Contains( "sha256sums_x86_64=('SKIP')\n", recipe.BuildFile( ) );
        Assert.Contains( "\tsha256sums_x86_64 = SKIP\n", recipe.SourceInfo( ) );
    }

    [Fact]
    public void AReleasePinsEachArchiveFromItsChecksums( )
    {
        var listing = $"{X86}  wayscriber-v1.2.3-linux-x86_64.tar.gz\n{Arm}  wayscriber-v1.2.3-linux-aarch64.tar.gz\n{X86}  manifest.json\n";
        var recipe = Pinned( PackagingFixtures.Default, listing );

        var buildFile = recipe.BuildFile( );
        var sourceInfo = recipe.SourceInfo( );
        var archive = "${_package}-v${pkgver}-linux-x86_64.tar.gz";
        var source = $"source_x86_64=(\"{archive}::{Downloads}/v${{pkgver}}/{archive}\")\n";
        var printed = $"\tsource_x86_64 = wayscriber-v1.2.3-linux-x86_64.tar.gz::{Downloads}/v1.2.3/wayscriber-v1.2.3-linux-x86_64.tar.gz\n";

        Assert.Contains( "pkgname=wayscriber-bin\n_package=wayscriber\npkgver=1.2.3\npkgrel=2\n", buildFile );
        Assert.Contains( "arch=('x86_64' 'aarch64')\n", buildFile );
        Assert.Contains( source + $"sha256sums_x86_64=('{X86}')\n", buildFile );
        Assert.Contains( $"sha256sums_aarch64=('{Arm}')\n", buildFile );
        Assert.Contains( printed + $"\tsha256sums_x86_64 = {X86}\n", sourceInfo );
        Assert.EndsWith( $"\tsha256sums_aarch64 = {Arm}\n\npkgname = wayscriber-bin\n", sourceInfo );
    }

    [Fact]
    public void AReleaseWithoutItsX86ArchiveIsRefused( )
    {
        Assert.Throws<InvalidDataException>( ( ) => Pinned( PackagingFixtures.Default, $"{Arm}  wayscriber-v1.2.3-linux-aarch64.tar.gz\n" ) );
    }

    [Fact]
    public void TheDefaultPackageRelatesOnlyToItsOwnNames( )
    {
        var recipe = AurRecipe.Unpinned( PackagingFixtures.Default, PackagingFixtures.Version );

        var relations = Relation
            .Matches( recipe.SourceInfo( ) )
            .Select( match => match.Groups[1].Value + " " + match.Groups[2].Value )
            .ToArray( );

        string[] expected = ["provides wayscriber", "provides wayscriber-configurator", "conflicts wayscriber", "conflicts wayscriber-configurator"];

        Assert.Equal( expected, relations );
    }

    [Fact]
    public void ANonWayscriberPackageRelatesOnlyToItsOwnNamesAndNamesNoRustPackage( )
    {
        var recipe = AurRecipe.Unpinned( PackagingFixtures.SharpMarker, PackagingFixtures.Version );

        var relations = Relation
            .Matches( recipe.SourceInfo( ) )
            .Select( match => match.Groups[1].Value + " " + match.Groups[2].Value )
            .ToArray( );

        string[] expected = ["provides sharpmarker", "provides sharpmarker-configurator", "conflicts sharpmarker", "conflicts sharpmarker-configurator"];

        Assert.Equal( expected, relations );
        Assert.DoesNotContain( "wayscriber", recipe.BuildFile( ), StringComparison.OrdinalIgnoreCase );
    }

    [Fact]
    public void WayscribersIdentityTakesOverTheRustPackagesNames( )
    {
        var recipe = AurRecipe.Unpinned( PackagingFixtures.Wayscriber, "1.0.0" );

        Assert.Equal( "wayscriber-bin", recipe.Name );
        Assert.Contains( "provides=('wayscriber' 'wayscriber-configurator')\nconflicts=('wayscriber' 'wayscriber-configurator')\n", recipe.BuildFile( ) );
        Assert.Contains( "url='https://wayscriber.com'\n", recipe.BuildFile( ) );
        Assert.Empty( recipe.Problems( recipe.BuildFile( ), recipe.SourceInfo( ) ) );
    }

    [Fact]
    public void ARenderedRecipeReadsBackAndAnEditIsReported( )
    {
        var recipe = Pinned( PackagingFixtures.SharpMarker, $"{X86}  sharpmarker-v1.2.3-linux-x86_64.tar.gz\n" );
        var buildFile = recipe.BuildFile( );
        var sourceInfo = recipe.SourceInfo( );

        var read = AurRecipe.Parse( PackagingFixtures.SharpMarker, buildFile );
        var edited = buildFile.Replace( "    'wl-clipboard'\n", "    'wl-clipboard'\n    'grim'\n", StringComparison.Ordinal );
        var borrowed = sourceInfo.Replace( "\tconflicts = sharpmarker\n", "\tconflicts = wayscriber\n", StringComparison.Ordinal );

        Assert.Equal( buildFile, read.BuildFile( ) );
        Assert.Empty( read.Problems( buildFile, sourceInfo ) );
        Assert.Single( read.Problems( edited, sourceInfo ) );
        Assert.Contains( ".SRCINFO conflicts a Rust Wayscriber package: wayscriber", read.Problems( buildFile, borrowed ) );
    }

    [Fact]
    public void AnUnpinnedOrDifferentChecksumDisagreesWithTheRelease( )
    {
        var checksums = ReleaseChecksums.Parse( $"{X86}  wayscriber-v1.2.3-linux-x86_64.tar.gz\n" );
        var unpinned = AurRecipe.Unpinned( PackagingFixtures.Default, PackagingFixtures.Version );
        var pinned = Pinned( PackagingFixtures.Default, $"{X86}  wayscriber-v1.2.3-linux-x86_64.tar.gz\n" );
        var other = pinned with { Sources = [new ArchiveSource( "x86_64", Arm )] };
        string[] expected = [$"sha256sums_x86_64 is {Arm}, but checksums.txt lists {X86} for wayscriber-v1.2.3-linux-x86_64.tar.gz"];

        Assert.Single( unpinned.ChecksumProblems( checksums ) );
        Assert.Empty( pinned.ChecksumProblems( checksums ) );
        Assert.Equal( expected, other.ChecksumProblems( checksums ) );
    }

    private static AurRecipe Pinned( PackageIdentity identity, string checksums )
    {
        var sources = ArchiveSource.Pinned( ReleaseChecksums.Parse( checksums ), identity, PackagingFixtures.Version );

        return new AurRecipe( identity, PackagingFixtures.Version, 2, sources );
    }
}
