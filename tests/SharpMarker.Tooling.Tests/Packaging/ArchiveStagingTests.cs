using System.Formats.Tar;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class ArchiveStagingTests
{
    [Theory]
    [InlineData( "wayscriber" )]
    [InlineData( "sharpmarker" )]
    public async Task StagedCompletionsUseThePackageLauncherAndKeepTheImportFlag( string binary )
    {
        using var folder = new Workspace( );
        var identity = binary == "wayscriber" ? PackagingFixtures.Default : PackagingFixtures.SharpMarker;
        var entries = PackagingFixtures.ReadArchive( await PackagingFixtures.BuildArchive( folder, identity ) );

        var bash = entries[$"share/bash-completion/completions/{binary}"].Text;
        Assert.Contains( $"_{binary}() {{", bash, StringComparison.Ordinal );
        Assert.Contains( $"complete -F _{binary} {binary}", bash, StringComparison.Ordinal );
        Assert.Contains( " --import-wayscriber ", bash, StringComparison.Ordinal );

        var zsh = entries[$"share/zsh/site-functions/_{binary}"].Text;
        Assert.StartsWith( $"#compdef {binary}", zsh, StringComparison.Ordinal );
        Assert.Contains( "'--import-wayscriber'", zsh, StringComparison.Ordinal );

        var fish = entries[$"share/fish/vendor_completions.d/{binary}.fish"].Text;
        Assert.Contains( $"complete --command {binary} --long-option import-wayscriber\n", fish, StringComparison.Ordinal );
    }

    [Fact]
    public async Task TheStagedArchiveMeetsTheContractAndIsListedWithItsChecksum( )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.Default;
        var archive = await PackagingFixtures.BuildArchive( folder, identity );
        var checksums = ReleaseChecksums.Load( Path.Combine( Path.GetDirectoryName( archive )!, "checksums.txt" ) );

        Assert.Equal( "wayscriber-v1.2.3-linux-x86_64.tar.gz", Path.GetFileName( archive ) );
        Assert.Empty( ReleaseArchiveLayout.Problems( archive, identity, PackagingFixtures.Version, ReleaseArchive.X8664 ) );
        Assert.Equal( ReleaseChecksums.Hash( archive ), checksums.Require( Path.GetFileName( archive ) ) );
    }

    [Fact]
    public async Task TheLibraryFolderHoldsTheOverlayItsLibrariesAndTheConfiguratorUnderItsOwnName( )
    {
        using var folder = new Workspace( );
        var entries = PackagingFixtures.ReadArchive( await PackagingFixtures.BuildArchive( folder, PackagingFixtures.Default ) );

        Assert.Equal( TarEntryType.RegularFile, entries["lib/wayscriber/wayscriber"].Type );
        Assert.Equal( TarEntryType.RegularFile, entries["lib/wayscriber/libSkiaSharp.so"].Type );
        Assert.Equal( TarEntryType.RegularFile, entries["lib/wayscriber/configurator/wayscriber-configurator"].Type );
        Assert.Equal( "../lib/wayscriber/wayscriber", entries["bin/wayscriber"].LinkTarget );
        Assert.Equal( "../lib/wayscriber/configurator/wayscriber-configurator", entries["bin/wayscriber-configurator"].LinkTarget );
        Assert.DoesNotContain( "lib/wayscriber/configurator/LICENSE", entries.Keys );
        Assert.DoesNotContain( "lib/wayscriber/configurator/licenses", entries.Keys );
        Assert.Equal( "MIT License stand-in", entries["share/licenses/wayscriber/LICENSE"].Text );
        Assert.Equal( "SkiaSharp licence stand-in", entries["share/licenses/wayscriber/licenses/SkiaSharp-MIT.txt"].Text );
    }

    [Fact]
    public async Task TheLibraryFolderIsMarkedAndRecordedAsInstallLocalRecordsItsReleases( )
    {
        using var folder = new Workspace( );
        var archive = await PackagingFixtures.BuildArchive( folder, PackagingFixtures.Default );
        var unpacked = Path.Combine( folder.Root, "unpacked" );
        ReleaseTarball.Extract( archive, unpacked );

        var library = Path.Combine( unpacked, "wayscriber-v1.2.3-linux-x86_64/lib/wayscriber" );

        Assert.True( File.Exists( Path.Combine( library, ".wayscriber-release" ) ) );
        Assert.True( ReleaseBundle.Verify( library ) );
    }

    [Fact]
    public async Task EveryInstalledNameFollowsTheIdentitySoTheWayscriberSwitchIsOneChange( )
    {
        using var first = new Workspace( );
        using var second = new Workspace( );
        var today = PackagingFixtures.ReadArchive( await PackagingFixtures.BuildArchive( first, PackagingFixtures.SharpMarker ) );
        var later = PackagingFixtures.ReadArchive( await PackagingFixtures.BuildArchive( second, PackagingFixtures.Wayscriber ) );

        // The release record and the Configurator's executable keep their names; everything installed is named after the identity.
        var renamed = today.Keys
            .Select( path => path.Replace( "sharpmarker", "wayscriber", StringComparison.Ordinal ) )
            .Order( StringComparer.Ordinal );

        Assert.Equal( renamed, later.Keys.Order( StringComparer.Ordinal ) );
        Assert.Contains( "share/icons/hicolor/scalable/apps/wayscriber.svg", later.Keys );
        Assert.Contains( "share/icons/hicolor/symbolic/apps/wayscriber-symbolic.svg", later.Keys );
        Assert.Contains( "share/icons/hicolor/22x22/status/wayscriber.png", later.Keys );
        Assert.Contains( "share/pixmaps/wayscriber-configurator.png", later.Keys );
        Assert.Contains( "lib/systemd/user/wayscriber.service", later.Keys );
    }

    [Fact]
    public async Task TheDesktopEntriesAndServiceNameTheIdentitysProgramsAndIcons( )
    {
        using var folder = new Workspace( );
        var entries = PackagingFixtures.ReadArchive( await PackagingFixtures.BuildArchive( folder, PackagingFixtures.Wayscriber ) );
        var desktop = entries["share/applications/wayscriber.desktop"].Text!;
        var configurator = entries["share/applications/wayscriber-configurator.desktop"].Text!;
        var service = entries["lib/systemd/user/wayscriber.service"].Text!;

        Assert.Contains( "\nName=Wayscriber\n", desktop );
        Assert.Contains( "\nExec=\"/usr/bin/wayscriber\" --active\nTryExec=/usr/bin/wayscriber\nIcon=wayscriber\n", desktop );
        Assert.Contains( "\nName=Wayscriber Configurator\n", configurator );
        Assert.Contains( "\nExec=\"/usr/bin/wayscriber-configurator\"\nTryExec=/usr/bin/wayscriber-configurator\n", configurator );
        Assert.Contains( "\nIcon=wayscriber-configurator\n", configurator );
        Assert.Contains( "\nDescription=Wayscriber daemon\n", service );
        Assert.Contains( "\nExecStart=\"/usr/bin/wayscriber\" --daemon\n", service );
        Assert.DoesNotContain( "SharpMarker", desktop + configurator + service );
    }

    [Fact]
    public async Task TheOverlaysEntryAndServiceAreTheApplicationsOwnWithTheIdentityAdded( )
    {
        using var folder = new Workspace( );
        var entries = PackagingFixtures.ReadArchive( await PackagingFixtures.BuildArchive( folder, PackagingFixtures.Default ) );
        var own = SharpMarker.Config.IntegrationFiles.DesktopEntry( "/usr/bin/wayscriber" );
        var packaged = entries["share/applications/wayscriber.desktop"].Text!;

        Assert.Equal( own, packaged.Replace( "TryExec=/usr/bin/wayscriber\nIcon=wayscriber\n", "", StringComparison.Ordinal ) );
        Assert.Equal( SharpMarker.Config.IntegrationFiles.Service( "/usr/bin/wayscriber" ), entries["lib/systemd/user/wayscriber.service"].Text );
    }

    [Fact]
    public async Task EntriesAreOwnedByRootWithNormalModesAndTheCommitsTime( )
    {
        using var folder = new Workspace( );
        var entries = PackagingFixtures.ReadArchive( await PackagingFixtures.BuildArchive( folder, PackagingFixtures.Default ) );

        Assert.All( entries.Values, entry => Assert.Equal( 0, entry.Uid ) );
        Assert.All( entries.Values, entry => Assert.Equal( PackagingFixtures.Tagged.CommitTime, entry.Time ) );
        Assert.Equal( PackagingFixtures.Executable, entries[""].Mode );
        Assert.Equal( PackagingFixtures.Executable, entries["share/icons/hicolor/16x16/apps"].Mode );
        Assert.Equal( PackagingFixtures.Executable, entries["lib/wayscriber/libSkiaSharp.so"].Mode );
        Assert.Equal( PackagingFixtures.Readable, entries["share/applications/wayscriber.desktop"].Mode );
        Assert.Equal( PackagingFixtures.Readable, entries["lib/wayscriber/.wayscriber-files.json"].Mode );
    }

    [Fact]
    public async Task TheSameTreePacksToTheSameBytes( )
    {
        using var folder = new Workspace( );
        var archive = await PackagingFixtures.BuildArchive( folder, PackagingFixtures.Default );
        var top = Path.Combine( folder.Root, "stage/wayscriber-v1.2.3-linux-x86_64" );
        var again = Path.Combine( folder.Root, "again.tar.gz" );

        ReleaseTarball.Write( top, again, PackagingFixtures.Tagged.CommitTime );

        Assert.Equal( ReleaseChecksums.Hash( archive ), ReleaseChecksums.Hash( again ) );
    }

    [Fact]
    public async Task TheArchiveHoldsOnlyTheUsrTree( )
    {
        using var folder = new Workspace( );
        var entries = PackagingFixtures.ReadArchive( await PackagingFixtures.BuildArchive( folder, PackagingFixtures.Default ) );

        var topLevel = entries.Keys
            .Where( path => !path.Contains( '/', StringComparison.Ordinal ) )
            .Order( StringComparer.Ordinal );

        Assert.Equal( ["", "bin", "lib", "share"], topLevel );
    }

    [Fact]
    public async Task TheNotesAreRenderedForTheReleaseAndADevelopmentBuildSaysSo( )
    {
        using var release = new Workspace( );
        using var development = new Workspace( );
        var released = PackagingFixtures.ReadArchive( await PackagingFixtures.BuildArchive( release, PackagingFixtures.Default ) );
        var developed = PackagingFixtures.ReadArchive( await PackagingFixtures.BuildArchive( development, PackagingFixtures.Default,
            PackagingFixtures.Tagged with { Tag = null, Development = true } ) );

        var notes = released["share/doc/wayscriber/README.md"].Text!;

        Assert.StartsWith( "# Wayscriber 1.2.3\n", notes );
        Assert.Contains( $"Release 1.2.3, built from tag v1.2.3, commit {PackagingFixtures.Commit}.", notes );
        Assert.Contains( "systemctl --user daemon-reload && systemctl --user enable --now wayscriber.service", notes );
        Assert.Contains( "`sha256sum --check --ignore-missing checksums.txt`", notes );
        Assert.Contains( "\n   tar -xzf wayscriber-v1.2.3-linux-*.tar.gz --strip-components=1 -C ~/.local/opt/wayscriber-v1.2.3\n", notes );
        Assert.Contains( "`ln -s ~/.local/opt/wayscriber-v1.2.3/bin/wayscriber ~/.local/bin/`", notes );
        Assert.DoesNotContain( "{{", notes );
        Assert.Contains( $"Development build of 1.2.3 from a working tree at commit {PackagingFixtures.Commit}; it is not a published release.",
            developed["share/doc/wayscriber/README.md"].Text );
    }

    [Fact]
    public void AConfiguratorWithOtherNoticesIsRefused( )
    {
        using var folder = new Workspace( );
        var published = PackagingFixtures.Published( folder );
        File.WriteAllText( Path.Combine( published.ConfiguratorFolder, "licenses/Extra-MIT.txt" ), "another licence" );
        var staging = new ArchiveStaging( PackagingFixtures.Default, PackagingFixtures.Version, PackagingFixtures.Tagged, Workspace.Repository );

        var error = Assert.Throws<InvalidDataException>( ( ) => staging.Stage( published, Path.Combine( folder.Root, "stage" ) ) );

        Assert.Equal( "The overlay and the Configurator must ship the same licence, notices and licence texts.", error.Message );
    }

    [Fact]
    public async Task AnOutputFolderOfAnotherRevisionIsNotMixedIn( )
    {
        using var folder = new Workspace( );
        using var again = new Workspace( );
        var archive = await PackagingFixtures.BuildArchive( folder, PackagingFixtures.Default );
        var hash = ReleaseChecksums.Hash( archive );
        var other = PackagingFixtures.Tagged with { Commit = new string( 'f', 40 ) };
        var staging = new ArchiveStaging( PackagingFixtures.Default, PackagingFixtures.Version, other, Workspace.Repository );

        var error = await Assert.ThrowsAsync<InvalidOperationException>( ( ) => staging.Build( PackagingFixtures.Published( again ),
            Path.Combine( again.Root, "stage" ), Path.GetDirectoryName( archive )!, ReleaseArchive.X8664 ) );

        Assert.Contains( "describes another release", error.Message );
        Assert.Equal( hash, ReleaseChecksums.Hash( archive ) );
    }
}
