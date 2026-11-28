using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class NixRecipeTests
{
    private const string Empty = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";

    private const string Zero = "0000000000000000000000000000000000000000000000000000000000000000";

    // The committed recipe may be unpinned or pinned to a published release; either way it is the identity's rendering.
    [Fact]
    public void TheCommittedRecipeIsTheDefaultIdentitysRendering( )
    {
        var text = File.ReadAllText( Path.Combine( Workspace.Repository, NixRecipe.DefaultPath ) );

        Assert.Equal( text, NixRecipe.Parse( PackagingFixtures.Default, text ).Text( ) );
    }

    [Fact]
    public void ARenderedRecipeReadsBackWithItsVersionAndHashes( )
    {
        var checksums = ReleaseChecksums.Parse( $"{Empty}  wayscriber-v1.2.3-linux-x86_64.tar.gz\n{Zero}  wayscriber-v1.2.3-linux-aarch64.tar.gz\n" );
        var sources = ArchiveSource.Pinned( checksums, PackagingFixtures.Default, PackagingFixtures.Version );
        var text = new NixRecipe( PackagingFixtures.Default, PackagingFixtures.Version, sources ).Text( );
        var unpinned = new NixRecipe( PackagingFixtures.Default, PackagingFixtures.Version, ArchiveSource.Unpinned ).Text( );

        var read = NixRecipe.Parse( PackagingFixtures.Default, text );

        Assert.Equal( "1.2.3", read.Version );
        Assert.Equal( sources, read.Sources );
        Assert.Equal( text, read.Text( ) );
        Assert.Equal( ArchiveSource.Unpinned, NixRecipe.Parse( PackagingFixtures.Default, unpinned ).Sources );
        Assert.Contains( "      hash = lib.fakeHash;\n", unpinned );
    }

    [Fact]
    public void BothLaunchersFindTheProgramsTheAppRunsOnTheirPath( )
    {
        var text = new NixRecipe( PackagingFixtures.Default, PackagingFixtures.Version, ArchiveSource.Unpinned ).Text( );
        string[] packages =
            ["makeWrapper", "util-linux", "wl-clipboard", "xdg-utils", "libnotify", "tesseract", "ffmpeg-headless", "poppler-utils", "gpu-screen-recorder"];

        Assert.All( packages, package => Assert.Contains( $"\n  {package},\n", text ) );
        Assert.Contains( "  nativeBuildInputs = [\n    autoPatchelfHook\n    makeWrapper\n  ];\n", text );
        Assert.Contains( "    for launcher in $out/bin/${binary} $out/bin/${configurator}; do\n      wrapProgram \"$launcher\" \\\n", text );
        Assert.Contains( "        --prefix PATH : ${lib.makeBinPath requiredPrograms} \\\n", text );
        Assert.Contains( "        --suffix PATH : ${lib.makeBinPath optionalPrograms}\n", text );
        Assert.Contains( "  requiredPrograms = [\n    util-linux\n    wl-clipboard\n  ];\n", text );
    }

    [Fact]
    public void AnSriHashIsTheBase64OfTheChecksumsDigest( )
    {
        Assert.Equal( "sha256-47DEQpj8HBSa+/TImW+5JCeuQeRkm5NMpJWZG3hSuFU=", NixRecipe.SriHash( Empty ) );
    }

    [Fact]
    public void AReleasePinsEachSystemsArchive( )
    {
        var checksums = ReleaseChecksums.Parse( $"{Empty}  wayscriber-v1.2.3-linux-x86_64.tar.gz\n{Zero}  wayscriber-v1.2.3-linux-aarch64.tar.gz\n" );
        var sources = ArchiveSource.Pinned( checksums, PackagingFixtures.Default, PackagingFixtures.Version );

        var text = new NixRecipe( PackagingFixtures.Default, PackagingFixtures.Version, sources ).Text( );

        var x86 = "    x86_64-linux = {\n      arch = \"x86_64\";\n      hash = \"sha256-47DEQpj8HBSa+/TImW+5JCeuQeRkm5NMpJWZG3hSuFU=\";\n";
        var arm = "    aarch64-linux = {\n      arch = \"aarch64\";\n      hash = \"sha256-AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=\";\n";

        Assert.Contains( "  version = \"1.2.3\";\n", text );
        Assert.Contains( x86, text );
        Assert.Contains( arm, text );
        Assert.DoesNotContain( "lib.fakeHash;", text );
    }

    [Fact]
    public void TheRecipeTakesItsNamesFromTheIdentity( )
    {
        var text = new NixRecipe( PackagingFixtures.Wayscriber, "1.0.0", ArchiveSource.Unpinned ).Text( );

        Assert.Contains( "  package = \"wayscriber\";\n  binary = \"wayscriber\";\n  configurator = \"wayscriber-configurator\";\n", text );
        Assert.Contains( "  service = \"wayscriber.service\";\n", text );
        Assert.Contains( "    url = \"https://github.com/devmobasa/wayscriber/releases/download/v${finalAttrs.version}/" +
                         "${package}-v${finalAttrs.version}-linux-${source.arch}.tar.gz\";\n", text );
        Assert.DoesNotContain( "sharpmarker", text, StringComparison.OrdinalIgnoreCase );
    }
}
