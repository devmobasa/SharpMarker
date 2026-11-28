using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class InstallerTests
{
    [Fact]
    public async Task InstallUpgradePruneAndUninstallPreserveChangedReleasesWithoutPython( )
    {
        using var fixture = new InstallerFixture( );
        await fixture.Prepare( );
        fixture.SharpMarkerInstall( );
        var first = await fixture.Install( );
        Assert.True( first.ExitCode == 0, first.Output + first.Error );
        var firstRelease = Path.GetDirectoryName( LinuxFiles.Resolve( fixture.Launcher ) )!;
        AssertInstalledNotices( firstRelease );

        Assert.StartsWith( fixture.Prefix + "/lib/wayscriber/releases/release.", firstRelease, StringComparison.Ordinal );
        fixture.AssertSharpMarkerInstallUntouched( );
        var second = await fixture.Install( );
        Assert.True( second.ExitCode == 0, second.Output + second.Error );
        var current = Path.GetDirectoryName( LinuxFiles.Resolve( fixture.Launcher ) )!;
        Assert.NotEqual( current, firstRelease );
        File.WriteAllText( Path.Combine( current, "owner-note" ), "keep" );
        Assert.Equal( 0, (await fixture.Install( "--prune" )).ExitCode );
        Assert.False( Directory.Exists( firstRelease ) );
        Assert.True( Directory.Exists( current ) );
        Assert.Equal( 0, (await fixture.Install( "--uninstall" )).ExitCode );
        Assert.False( File.Exists( fixture.Launcher ) );
        Assert.True( Directory.Exists( current ) );
        fixture.AssertSharpMarkerInstallUntouched( );
    }

    [Fact]
    public async Task ARelativePrefixNamesTheCallersFolderForInstallPruneAndUninstall( )
    {
        using var fixture = new InstallerFixture( );
        await fixture.Prepare( );
        var caller = Directory.CreateDirectory( Path.Combine( fixture.Work.Root, "caller" ) ).FullName;

        var prefix = Path.Combine( caller, "relative-prefix" );
        var launcher = Path.Combine( prefix, "bin/wayscriber" );
        fixture.Environment["PREFIX"] = "relative-prefix";

        var first = await fixture.InstallFrom( caller );
        Assert.True( first.ExitCode == 0, first.Output + first.Error );
        var firstRelease = Path.GetDirectoryName( LinuxFiles.Resolve( launcher ) )!;
        Assert.StartsWith( prefix + "/lib/wayscriber/releases/release.", firstRelease, StringComparison.Ordinal );
        var second = await fixture.InstallFrom( caller );
        Assert.True( second.ExitCode == 0, second.Output + second.Error );
        var current = Path.GetDirectoryName( LinuxFiles.Resolve( launcher ) )!;

        var pruned = await fixture.InstallFrom( caller, "--prune" );
        Assert.True( pruned.ExitCode == 0, pruned.Output + pruned.Error );
        Assert.False( Directory.Exists( firstRelease ) );
        Assert.True( Directory.Exists( current ) );
        var removed = await fixture.InstallFrom( caller, "--uninstall" );
        Assert.True( removed.ExitCode == 0, removed.Output + removed.Error );
        Assert.False( File.Exists( launcher ) );
        Assert.False( Directory.Exists( current ) );
        Assert.False( Directory.Exists( Path.Combine( Workspace.Repository, "relative-prefix" ) ) );
    }

    [Theory]
    [InlineData( "wrong-version" )]
    [InlineData( "signal" )]
    public async Task FailedActivationRestoresThePreviousLauncherAndRemovesOnlyTheFailedRelease( string failure )
    {
        using var fixture = new InstallerFixture( );
        await fixture.Prepare( );
        var installed = await fixture.Install( );
        Assert.True( installed.ExitCode == 0, installed.Output + installed.Error );
        var previous = LinuxFiles.Resolve( fixture.Launcher );

        fixture.Environment["SM_FIXTURE_FAILURE"] = failure;
        var result = await fixture.Install( );
        Assert.NotEqual( 0, result.ExitCode );
        if ( failure == "signal" )
        {
            Assert.Equal( 143, result.ExitCode );
        }
        else
        {
            Assert.Contains( "Installed version verification failed", result.Error );
        }

        Assert.Equal( previous, LinuxFiles.Resolve( fixture.Launcher ) );
        var releases = Directory.EnumerateDirectories( Path.Combine( fixture.Prefix, "lib/wayscriber/releases" ) );
        Assert.Equal( Path.GetDirectoryName( previous ), Assert.Single( releases ) );
        Assert.Empty( Directory.EnumerateFileSystemEntries( Path.Combine( fixture.Prefix, "bin" ), ".wayscriber-backup.*" ) );
    }

    [Fact]
    public async Task AnUnknownLauncherIsNeverOverwrittenOrRemoved( )
    {
        using var fixture = new InstallerFixture( );
        await fixture.Prepare( );
        fixture.SharpMarkerInstall( );
        File.CreateSymbolicLink( fixture.Launcher, "../lib/sharpmarker-next/releases/release.old/sharpmarker-next" );

        var linked = await fixture.Install( );

        Assert.NotEqual( 0, linked.ExitCode );
        Assert.Contains( "Launcher does not belong to this installer: " + fixture.Launcher, linked.Error, StringComparison.Ordinal );
        Assert.Equal( "../lib/sharpmarker-next/releases/release.old/sharpmarker-next", new FileInfo( fixture.Launcher ).LinkTarget );

        // A Rust Wayscriber binary installed under the same name is the owner's, never this installer's.
        File.Delete( fixture.Launcher );
        File.WriteAllText( fixture.Launcher, "owner command" );

        Assert.NotEqual( 0, (await fixture.Install( )).ExitCode );
        Assert.NotEqual( 0, (await fixture.Install( "--uninstall" )).ExitCode );
        Assert.Equal( "owner command", File.ReadAllText( fixture.Launcher ) );
        Assert.False( Directory.Exists( Path.Combine( fixture.Prefix, "lib/wayscriber/releases" ) ) );
        fixture.AssertSharpMarkerInstallUntouched( );
    }

    [Fact]
    public async Task UninstallWithoutAnEarlierInstallRemovesOnlyUnchangedMarkedReleases( )
    {
        using var fixture = new InstallerFixture( );
        await fixture.Prepare( );
        var installed = await fixture.Install( );
        Assert.True( installed.ExitCode == 0, installed.Output + installed.Error );
        var active = Path.GetDirectoryName( LinuxFiles.Resolve( fixture.Launcher ) )!;
        var unknown = fixture.Work.Write( "prefix/lib/wayscriber/releases/release.owner/note", "keep" );
        Assert.Equal( 0, (await fixture.Install( "--uninstall" )).ExitCode );
        Assert.False( File.Exists( fixture.Launcher ) );
        Assert.False( Directory.Exists( active ) );
        Assert.Equal( "keep", File.ReadAllText( unknown ) );
    }

    [Theory]
    [InlineData( "SharpMarker.App", "THIRD-PARTY-NOTICES.md" )]
    [InlineData( "SharpMarker.App", "LICENSE" )]
    [InlineData( "SharpMarker.Configurator", "THIRD-PARTY-NOTICES.md" )]
    [InlineData( "SharpMarker.Configurator", "LICENSE" )]
    public async Task MissingPublishedNoticesRefuseInstallationBeforeChangingTheLauncher( string project, string notice )
    {
        using var fixture = new InstallerFixture( );
        await fixture.Prepare( );
        fixture.SharpMarkerInstall( );
        fixture.Environment["SM_FIXTURE_MISSING_NOTICE"] = project + "/" + notice;

        var result = await fixture.Install( );
        Assert.NotEqual( 0, result.ExitCode );
        Assert.Contains( "Publish output is missing required notice:", result.Error, StringComparison.Ordinal );
        Assert.Contains( notice, result.Error, StringComparison.Ordinal );
        Assert.False( File.Exists( fixture.Launcher ) );
        Assert.False( Directory.Exists( Path.Combine( fixture.Prefix, "lib/wayscriber/releases" ) ) );
        fixture.AssertSharpMarkerInstallUntouched( );
    }

    private static void AssertInstalledNotices( string release )
    {
        foreach ( var directory in new[] { release, Path.Combine( release, LocalNames.Configurator ) } )
        {
            Assert.Equal( File.ReadAllBytes( Path.Combine( Workspace.Repository, LocalNames.Notices ) ),
                File.ReadAllBytes( Path.Combine( directory, LocalNames.Notices ) ) );
            Assert.Equal( File.ReadAllBytes( Path.Combine( Workspace.Repository, LocalNames.License ) ),
                File.ReadAllBytes( Path.Combine( directory, LocalNames.License ) ) );

            foreach ( var source in Directory.GetFiles( Path.Combine( Workspace.Repository, LocalNames.Licenses ), LocalNames.LicensePattern ) )
            {
                var installed = Path.Combine( directory, LocalNames.Licenses, Path.GetFileName( source ) );
                Assert.Equal( File.ReadAllBytes( source ), File.ReadAllBytes( installed ) );
            }
        }
    }

    private static class LocalNames
    {
        public const string Configurator = "configurator";

        public const string Notices = "THIRD-PARTY-NOTICES.md";

        public const string License = "LICENSE";

        public const string Licenses = "licenses";

        public const string LicensePattern = "*.txt";
    }
}
