namespace SharpMarker.Architecture.Tests;

/// <summary>
/// The install guide names only commands an install really has: it retires the Wayscriber 0.9 user unit that would shadow the packaged
/// one, and a source build, whose installer links only <c>wayscriber</c>, opens Settings another way.
/// </summary>
public sealed class InstallDocumentTests
{
    private const string Install = "docs/install.md";

    private const string Cli = "docs/cli.md";

    [Fact]
    public void ASourceBuildIsNotToldToRunACommandItsInstallerDoesNotCreate( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var installer = File.ReadAllText( Path.Combine( root, "install-local.sh" ) );
        var install = File.ReadAllText( Path.Combine( root, Install ) );

        Assert.DoesNotContain( "bin/wayscriber-configurator", installer );
        Assert.DoesNotContain( "From a source build, open `wayscriber-configurator`", install );
        Assert.Contains( "from a source build press <kbd>F11</kbd> in the overlay", install );
    }

    [Fact]
    public void TheReleaseCardExampleRequiresTheCompanionOnPath( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var lines = File.ReadAllLines( Path.Combine( root, Cli ) );

        var command = Assert.Single( lines, line => line.Contains( "`wayscriber-configurator --section whats-new`", StringComparison.Ordinal ) );
        Assert.Contains( "on your `PATH`", command );

        var sourceInstall = Assert.Single( lines, line => line.Contains( "`install-local.sh`", StringComparison.Ordinal ) );
        Assert.Contains( "**What's new** in the overlay's command palette", sourceInstall );
    }

    [Fact]
    public void TheGuideRetiresTheWayscriber09UserUnitThatWouldShadowThePackagedOne( )
    {
        var install = File.ReadAllText( Path.Combine( ProjectModel.RepositoryRoot( ), Install ) );

        Assert.Contains( "## Retiring earlier services, entries and shortcuts", install );
        Assert.Contains( "rm ~/.config/systemd/user/wayscriber.service", install );
    }

    [Fact]
    public void TheContentsLinksDirectlyToTheOnlyUpdatesHeading( )
    {
        var lines = File.ReadAllLines( Path.Combine( ProjectModel.RepositoryRoot( ), Install ) );

        Assert.Contains( lines, line => line.Contains( "[Updates](#updates)", StringComparison.Ordinal ) );
        Assert.Single( lines, line => line == "## Updates" );
        Assert.DoesNotContain( lines, line => line == "## Update check" );
    }
}
