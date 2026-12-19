using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SharpMarker.Interaction.Names;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

/// <summary>Where the chips sit, chosen in the overlay: the Settings pane's grid of places and Next Input HUD position.</summary>
public sealed partial class InputHudTests
{
    private const string SettingsPane = TokenNames.Settings;

    private const string Popup = "toolbar-popup";

    [Theory]
    [InlineData( InputHudPosition.BottomCenter, InputHudPosition.BottomLeft, "Bottom left" )]
    [InlineData( InputHudPosition.BottomLeft, InputHudPosition.TopLeft, "Top left" )]
    [InlineData( InputHudPosition.TopLeft, InputHudPosition.TopCenter, "Top centre" )]
    [InlineData( InputHudPosition.TopCenter, InputHudPosition.TopRight, "Top right" )]
    [InlineData( InputHudPosition.TopRight, InputHudPosition.BottomRight, "Bottom right" )]
    [InlineData( InputHudPosition.BottomRight, InputHudPosition.BottomCenter, "Bottom centre" )]
    public void NextPositionStepsClockwiseAndNamesThePlaceWithoutTurningTheHudOn( InputHudPosition from, InputHudPosition to, string place )
    {
        var s = Scenario
            .Start( new AppConfig { InputHud = new( ) { Position = from } } )
            .Command( CommandNames.CycleInputHudPosition );

        Assert.Equal( to, s.App.State.InputHudOptions.Position );
        Assert.Equal( "Input HUD position: " + place, s.App.State.Notices.Text );
        Assert.False( s.App.Widgets.IsChecked( CommandNames.ToggleInputHud ) );
        Assert.Single( s.Effects.OfType<SaveOverlayPreferences>( ) );
        Assert.Empty( s.App.Commands.Get( CommandNames.CycleInputHudPosition ).Specification.DefaultBindings );
    }

    [Fact]
    public void ClickingAPlaceMovesTheShowingChipsAtOnceAndKeepsThePaneOpen( )
    {
        var s = On( )
            .Key( TestKeys.F12 );

        Assert.True( Chip( s ).Top > 300 );
        s.App.OpenToolbarMenu( SettingsPane, new( 300, 50, 340, 84 ) );
        Assert.True( ToolbarGridSupport.Visual( s, "hud-place:BottomCenter" ).Checked );
        Assert.Equal( "Top left", ToolbarGridSupport.HintOf( s, "hud-place:TopLeft" ) );

        // F12 above toggled the status bar, a remembered choice of its own.
        s.Effects.Clear( );
        ToolbarGridSupport.Click( s, "hud-place:TopLeft" );

        var chip = Chip( s );
        Assert.True( chip.Top < 300 );
        Assert.True( chip.Left < 80 );
        Assert.Contains( Popup, s.Surfaces );
        Assert.True( ToolbarGridSupport.Visual( s, "hud-place:TopLeft" ).Checked );
        Assert.False( ToolbarGridSupport.Visual( s, "hud-place:BottomCenter" ).Checked );
        Assert.Single( s.Effects.OfType<SaveOverlayPreferences>( ) );
        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleInputHud ) );
    }

    [Fact]
    public void ThePaneFollowsAPlaceChosenWhileItIsOpen( )
    {
        var s = Scenario.Start( );
        s.App.OpenToolbarMenu( SettingsPane, new( 300, 50, 340, 84 ) );
        s.App.Execute( CommandNames.CycleInputHudPosition );

        Assert.True( ToolbarGridSupport.Visual( s, "hud-place:BottomLeft" ).Checked );
        Assert.False( ToolbarGridSupport.Visual( s, "hud-place:BottomCenter" ).Checked );
    }

    [Theory]
    [InlineData( "overlay-more:input-hud", "inputHud", "Input HUD settings…" )]
    [InlineData( "overlay-more:click-highlights", "clickHighlight", "Click highlight settings…" )]
    public void EachRowsEllipsisOpensItsFeaturesSettingsAtItsSwitch( string button, string section, string hint )
    {
        var s = Scenario.Start( );
        s.App.OpenToolbarMenu( SettingsPane, new( 300, 50, 340, 84 ) );
        Assert.Equal( "…", ToolbarGridSupport.Visual( s, button ).Label );
        Assert.Equal( hint, ToolbarGridSupport.HintOf( s, button ) );

        ToolbarGridSupport.Click( s, button );

        var request = Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( section, request.Section );
        Assert.Equal( new ConfiguratorFieldTarget( section, "enabled" ), request.Field );
        Assert.Equal( request.Field, ConfiguratorFieldTarget.Parse( request.Field!.ToString( ) ) );
        Assert.DoesNotContain( Popup, s.Surfaces );
    }

    [Fact]
    public void ArrowsMoveWithinThePlaceGridAndLeaveItForTheRowsAroundIt( )
    {
        var s = Scenario.Start( );
        s.App.OpenToolbarMenu( SettingsPane, new( 300, 50, 340, 84 ) );
        ToolbarGridSupport.FocusByTab( s, "hud-place:TopLeft" );

        s.Key( TestKeys.ArrowRight );
        Assert.Equal( "hud-place:TopCenter", ToolbarGridSupport.Focused( s ) );
        s.Key( TestKeys.ArrowDown );
        Assert.Equal( "hud-place:BottomCenter", ToolbarGridSupport.Focused( s ) );
        s.Key( TestKeys.ArrowDown );
        Assert.Equal( CommandIds.PresentToggleClickHighlights, ToolbarGridSupport.Focused( s ) );

        ToolbarGridSupport.FocusByTab( s, "hud-place:TopRight" );
        s.Key( TestKeys.ArrowUp );
        Assert.Equal( "overlay-more:input-hud", ToolbarGridSupport.Focused( s ) );

        ToolbarGridSupport.FocusByTab( s, "hud-place:BottomRight" );
        s.Key( TestKeys.Enter );
        Assert.Equal( InputHudPosition.BottomRight, s.App.State.InputHudOptions.Position );
        Assert.Equal( "hud-place:BottomRight", ToolbarGridSupport.Focused( s ) );
    }

    private static Rect2 Chip( Scenario s ) => s
        .App.Build( )
        .First( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) ).Bounds;
}
