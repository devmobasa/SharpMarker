using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The input HUD keeps its row until its chips, the chrome revision or what it keeps clear of changes. Each way the state changes, a
/// command, a configuration reload, a palette preview and a language swap, shows on the row at the next frame.
/// </summary>
public sealed class InputHudRebuildTests
{
    [Fact]
    public void ACommandThatMovesTheHudMovesTheChips( )
    {
        var s = Showing( );
        var before = Row( s );

        s.Command( CommandNames.CycleInputHudPosition );

        Assert.NotEqual( before, Row( s ) );
    }

    [Fact]
    public void AConfigurationReloadMovesTheChipsToThePlaceItNames( )
    {
        var s = Showing( );
        var config = s.App.State.Config;
        var before = Row( s );

        s.App.ApplyConfiguration( config with { InputHud = config.InputHud with { Position = InputHudPosition.TopLeft } } );

        Assert.True( Row( s ).Top < before.Top );
    }

    [Fact]
    public void APalettePreviewMovesTheChipsToThePlaceItPreviews( )
    {
        var s = Showing( );
        s.Command( PaletteCommandNames.HudPosition );
        var before = Row( s );
        var place = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Label: "Top left" } )
            .Bounds.Center;

        s
            .Move( place.X, place.Y )
            .Advance( 150 );

        Assert.Equal( InputHudPosition.TopLeft, s.App.State.InputHudOptions.Position );
        Assert.True( Row( s ).Top < before.Top );
    }

    [Fact]
    public void ALanguageSwapShowsTheNewText( )
    {
        var s = Showing( );
        Assert.Contains( Labels( s ), label => label == "Middle click" );

        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );

        Assert.Contains( Labels( s ), label => label == PseudoLocale.Expand( "Middle click" ) );
    }

    /// <summary>The HUD on, at the bottom centre, showing a middle click.</summary>
    private static Scenario Showing( )
    {
        var config = new AppConfig { Overlay = new( ) { AnimatePalette = false }, InputHud = new( ) { Enabled = true } };
        var s = Scenario.Start( Scenario.StillToolbar( config ), size: new( 1600, 900 ) );

        return s
            .Press( 800, 450, button: MouseButton.Middle )
            .Release( button: MouseButton.Middle );
    }

    private static DisplayNode[] Nodes( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) )
    ];

    private static Rect2 Row( Scenario s ) => Nodes( s )[0].Bounds;

    private static string[] Labels( Scenario s ) =>
    [
        .. Nodes( s )
            .Select( node => node.Payload )
            .OfType<ChipVisual>( )
            .Select( chip => chip.Label )
    ];
}
