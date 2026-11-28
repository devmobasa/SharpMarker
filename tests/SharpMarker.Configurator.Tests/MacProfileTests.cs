using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class MacProfileTests
{
    [Theory]
    [InlineData( "--owner-pipe", "--section", "overlay", "--field", "overlay.onboardingHints" )]
    [InlineData( "--owner-pipe", "--section", "boards" )]
    [InlineData( )]
    public void ExplicitProfileIsAcceptedForSettings( params string[] target )
    {
        var root = Path.Combine( Path.GetTempPath( ), "mac-profile-test" );
        var launch = CompanionLaunch.Parse( ["--profile", root, .. target], null );

        var editor = Assert.IsType<CompanionLaunch.Editor>( launch );
        Assert.Equal( Path.Combine( root, "config.json" ), editor.ConfigPath );
        Assert.Equal( Path.Combine( root, "ui.json" ), editor.Paths.Ui );
        Assert.Equal( Path.Combine( root, "styles.json" ), editor.Paths.Styles );
        Assert.Equal( Path.Combine( root, "recent-sessions.json" ), editor.Paths.Catalogue );
        Assert.Equal( Path.Combine( root, "sessions" ), editor.Paths.SessionsDirectory );
        Assert.Equal( Path.Combine( root, "default.wayscriber" ), editor.Paths.DefaultSession );
        if ( target.Contains( "--field" ) )
        {
            Assert.Equal( "overlay.onboardingHints", editor.Field?.ToString( ) );
        }
    }

    [Fact]
    public void ExplicitProfileIsAcceptedForAboutWithTheOwnersBuildAndLanguage( )
    {
        var root = Path.Combine( Path.GetTempPath( ), "mac-profile-test" );
        var launch = CompanionLaunch.Parse( ["--profile", root, "--owner-pipe", "--about", "--app-build", "0.1.0+owner", "--ui-language", "en"], null );

        Assert.IsType<CompanionLaunch.About>( launch );
    }

    [Theory]
    [InlineData( "--profile" )]
    [InlineData( "--profile", "relative" )]
    [InlineData( "--profile", "/tmp/mac", "--profile", "/tmp/other" )]
    [InlineData( "--profile", "/tmp/mac", "--config", "/tmp/other/config.json" )]
    [InlineData( "--profile", "/tmp/mac", "--pick-session" )]
    [InlineData( "--profile", "/tmp/mac", "--owner-pipe", "--owner-pipe" )]
    public void IncompleteOrAmbiguousProfilesAreRefused( params string[] arguments ) =>
        Assert.IsType<CompanionLaunch.Invalid>( CompanionLaunch.Parse( arguments, null ) );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void OnlyMacSettingsAndAboutRequireACompleteProfile( bool about )
    {
        var launch = CompanionLaunch.Parse( about ? ["--about"] : [], null );
        Assert.True( launch.IsMissingMacProfile( true ) );
        Assert.False( launch.IsMissingMacProfile( false ) );

        var root = Path.Combine( Path.GetTempPath( ), "mac-profile-test" );
        var explicitLaunch = CompanionLaunch.Parse( about ? ["--profile", root, "--about"] : ["--profile", root], null );
        Assert.False( explicitLaunch.IsMissingMacProfile( true ) );
    }
}
