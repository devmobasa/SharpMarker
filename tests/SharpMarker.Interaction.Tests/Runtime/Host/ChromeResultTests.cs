using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ChromeResultTests
{
    [Fact]
    public void AHiddenToolbarOffersShowAgainWithoutHidingItOnALatePress( )
    {
        var s = Scenario.Start( ).Command( CommandNames.ToggleToolbar );
        var show = ResultButtonTests.Action( s, "Show again" );
        ResultButtonTests.Click( s, "Show again" );
        Assert.True( s.App.State.Toolbar.Visible );
        show.Run( );
        Assert.True( s.App.State.Toolbar.Visible );
    }

    [Theory]
    [InlineData( "zoom-pill", "hide-zoom", CommandNames.ToggleZoomChip )]
    [InlineData( "status", "hide-status", CommandNames.ToggleStatusBar )]
    [InlineData( "board-badge", "hide-badge", CommandNames.ToggleFloatingBadge )]
    [InlineData( "input-hud:0", "hide-hud", CommandNames.ToggleInputHud )]
    [InlineData( "presenter-timer", "hide-timer", CommandNames.TogglePresenterTimer )]
    public void EveryHiddenChromeOffersShowAgainAndALatePressLeavesItShown( string surface, string hide, string toggle )
    {
        var config = new AppConfig
        {
            Overlay = new( ) { FloatingBadgeAlways = true, ControlsDodge = false },
            InputHud = new( ) { Enabled = true }
        };
        var s = Scenario.Start( config, size: new( 1200, 900 ) ).Key( TestKeys.LowerA );
        if ( toggle == CommandNames.TogglePresenterTimer )
        {
            s.Command( toggle );
        }

        var at = s.App.Build( ).Single( node => node.Key.Owner == surface ).Bounds.Center;
        s.Press( at.X, at.Y, button: MouseButton.Right ).Release( button: MouseButton.Right );
        var button = s.App.Build( ).Single( node => node.Key.Owner == "toolbar-popup:chrome:" + hide ).Bounds.Center;
        s.Press( button.X, button.Y ).Release( );
        Assert.DoesNotContain( "toolbar-popup", s.Surfaces );
        Assert.Contains( "hidden", ResultButtonTests.Message( s ), StringComparison.Ordinal );
        var show = ResultButtonTests.Action( s, "Show again" );
        ResultButtonTests.Click( s, "Show again" );
        s.Key( TestKeys.LowerA ).Advance( 300 );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == surface );
        show.Run( );
        s.Key( TestKeys.LowerA ).Advance( 300 );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == surface );
    }

    [Theory]
    [InlineData( CommandNames.FocusNextOutput, "overlay.multiMonitor" )]
    [InlineData( CommandNames.ToggleToolbar, "toolbar.enabled" )]
    public void DisabledFeaturesOfferTheirExactSettings( string command, string field )
    {
        var config = new AppConfig { Overlay = new( ) { MultiMonitor = false }, Toolbar = new( ) { Enabled = false } };
        var s = Scenario.StartCanvas( config ).Command( command );
        ResultButtonTests.Click( s, "Settings" );
        Assert.Equal( field, Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) ).Field?.ToString( ) );
    }

    [Fact]
    public void FailedBackgroundSetupOffersTheBackgroundPage( )
    {
        var s = Scenario.StartCanvas( );
        s.App.BackgroundModeFinished( null, "Setup unavailable" );
        ResultButtonTests.Click( s, "Settings" );
        Assert.Equal( "background", Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) ).Section );
    }
}
