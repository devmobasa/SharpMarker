using System.Formats.Tar;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class ReleaseArchiveLayoutTests
{
    private const string Architecture = "x86_64";

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void AnArchiveLaidOutAsTheContractSaysHasNoProblems( )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.Default;

        Assert.Empty( Problems( folder, identity, PackagingFixtures.Contract( identity ) ) );
    }

    [Theory]
    [InlineData( "bin/wayscriber", "bin/wayscriber must be a relative link to lib/wayscriber/wayscriber" )]
    [InlineData( "bin/wayscriber-configurator",
        "bin/wayscriber-configurator must be a relative link to lib/wayscriber/configurator/wayscriber-configurator" )]
    [InlineData( "lib/systemd/user/wayscriber.service", "Missing file: lib/systemd/user/wayscriber.service" )]
    [InlineData( "share/applications/wayscriber-configurator.desktop", "Missing file: share/applications/wayscriber-configurator.desktop" )]
    [InlineData( "share/licenses/wayscriber/licenses/SkiaSharp-MIT.txt", "Missing the third-party licence texts: share/licenses/wayscriber/licenses/" )]
    [InlineData( "lib/wayscriber/libSkiaSharp.so", "No native library (*.so) beside wayscriber in lib/wayscriber" )]
    public void EachPartOfTheContractIsRequired( string removed, string problem )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.Default;
        var items = PackagingFixtures.Contract( identity );
        items.RemoveAll( item => item.Path == removed );

        Assert.Contains( problem, Problems( folder, identity, items ) );
    }

    [Theory]
    [InlineData( "share/applications/wayscriber.desktop", "Installs a file not named after the identity: share/applications/wayscriber.desktop" )]
    [InlineData( "share/icons/hicolor/64x64/apps/other.png", "Installs a file not named after the identity: share/icons/hicolor/64x64/apps/other.png" )]
    [InlineData( "README.md", "Not part of the /usr tree: README.md" )]
    [InlineData( "install.sh", "Not part of the /usr tree: install.sh" )]
    [InlineData( "lib/sharpmarker/source-checkout", "A local source-checkout marker: lib/sharpmarker/source-checkout" )]
    public void AFileOutsideTheContractOrNotNamedAfterTheIdentityIsReported( string added, string problem )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.SharpMarker;
        var items = PackagingFixtures.Contract( identity );
        items.Add( new PackagingFixtures.Item( added, TarEntryType.RegularFile, PackagingFixtures.Readable ) );

        Assert.Contains( problem, Problems( folder, identity, items ) );
    }

    [Theory]
    [InlineData( "bin/wayscriber" )]
    [InlineData( "lib/wayscriber" )]
    [InlineData( "share/applications/wayscriber" )]
    [InlineData( "share/icons/hicolor/64x64/wayscriber" )]
    [InlineData( "share/wayscriber" )]
    public void AFolderThatIsNeitherASharedParentNorTheIdentitysOwnIsReported( string added )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.SharpMarker;
        var items = PackagingFixtures.Contract( identity );
        items.Add( new PackagingFixtures.Item( added, TarEntryType.Directory, PackagingFixtures.Executable ) );
        items.Add( new PackagingFixtures.Item( added + "/sharpmarker", TarEntryType.RegularFile, PackagingFixtures.Executable ) );

        Assert.Contains( "A folder that is neither a shared parent nor the identity's own: " + added, Problems( folder, identity, items ) );
    }

    [Fact]
    public void AFolderAnEntryImpliesIsCheckedThoughTheListingNamesNoFolder( )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.Default;
        var items = PackagingFixtures.Contract( identity );
        items.Add( new PackagingFixtures.Item( "bin/wayscriber/wayscriber", TarEntryType.RegularFile, PackagingFixtures.Executable ) );

        Assert.Contains( "A folder that is neither a shared parent nor the identity's own: bin/wayscriber", Problems( folder, identity, items ) );
    }

    [Fact]
    public void TheCompanionKeepsTheNameTheOverlayStartsItBy( )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.Default;
        var items = PackagingFixtures.Contract( identity );
        items.RemoveAll( item => item.Path is "bin/wayscriber-configurator" or "lib/wayscriber/configurator/wayscriber-configurator" );
        items.Add( new PackagingFixtures.Item( "lib/wayscriber/configurator/settings", TarEntryType.RegularFile, PackagingFixtures.Executable ) );
        items.Add( new PackagingFixtures.Item( "bin/wayscriber-configurator", TarEntryType.SymbolicLink, PackagingFixtures.Executable,
            "../lib/wayscriber/configurator/settings" ) );

        var problems = Problems( folder, identity, items );

        Assert.Contains( "Missing executable: lib/wayscriber/configurator/wayscriber-configurator", problems );
        Assert.Contains( "bin/wayscriber-configurator must be a relative link to lib/wayscriber/configurator/wayscriber-configurator", problems );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void LicenceTextsNamedAfterAnotherProjectAreInsideTheIdentitysOwnFolder( )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.Default;
        var items = PackagingFixtures.Contract( identity );
        var licence = "share/licenses/wayscriber/licenses/Wayscriber-MIT.txt";
        items.Add( new PackagingFixtures.Item( licence, TarEntryType.RegularFile, PackagingFixtures.Readable ) );

        Assert.Empty( Problems( folder, identity, items ) );
    }

    [Theory]
    [InlineData( "/usr/lib/wayscriber/wayscriber" )]
    [InlineData( "../../../../etc/passwd" )]
    [InlineData( "../lib/wayscriber/missing" )]
    public void AnAbsoluteEscapingOrDanglingLinkIsReported( string target )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.Default;
        var items = PackagingFixtures.Contract( identity );
        items.Add( new PackagingFixtures.Item( "bin/wayscriber-extra", TarEntryType.SymbolicLink, PackagingFixtures.Executable, target ) );

        Assert.Contains( "A link that is absolute, leaves the archive or leads nowhere: bin/wayscriber-extra -> " + target,
            Problems( folder, identity, items ) );
    }

    [Fact]
    public void ANonExecutableOverlayIsReported( )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.Default;
        var items = PackagingFixtures.Contract( identity );
        items.RemoveAll( item => item.Path == "lib/wayscriber/wayscriber" );
        items.Add( new PackagingFixtures.Item( "lib/wayscriber/wayscriber", TarEntryType.RegularFile, PackagingFixtures.Readable ) );

        Assert.Contains( "Missing executable: lib/wayscriber/wayscriber", Problems( folder, identity, items ) );
    }

    [Fact]
    public void AnEntryOutsideTheTopDirectoryIsReported( )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.Default;
        var archive = Path.Combine( folder.Root, ReleaseArchive.FileName( identity, PackagingFixtures.Version, Architecture ) );
        PackagingFixtures.WriteArchive( archive, "wayscriber-v9.9.9-linux-x86_64", PackagingFixtures.Contract( identity ) );

        var problems = ReleaseArchiveLayout.Problems( archive, identity, PackagingFixtures.Version, Architecture );

        Assert.Contains( "Outside the top directory wayscriber-v1.2.3-linux-x86_64: wayscriber-v9.9.9-linux-x86_64/bin/wayscriber", problems );
    }

    private static IReadOnlyList<string> Problems( Workspace folder, PackageIdentity identity, IEnumerable<PackagingFixtures.Item> items )
    {
        var archive = Path.Combine( folder.Root, ReleaseArchive.FileName( identity, PackagingFixtures.Version, Architecture ) );
        PackagingFixtures.WriteArchive( archive, ReleaseArchive.TopDirectory( identity, PackagingFixtures.Version, Architecture ), items );

        return ReleaseArchiveLayout.Problems( archive, identity, PackagingFixtures.Version, Architecture );
    }
}
