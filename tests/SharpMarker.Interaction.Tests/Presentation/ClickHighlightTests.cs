using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.TestSupport;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

public sealed class ClickHighlightTests
{
    [Theory]
    [InlineData( 150 )]
    [InlineData( 1500 )]
    public void ReloadChangesExistingRingsAndTheirDeadline( int duration )
    {
        var config = Scenario.StillToolbar( new( ) { ClickHighlight = new( ) { Enabled = true } } );
        var s = Scenario
            .Start( config )
            .Press( 300, 300 )
            .Release( );

        var first = Ring( s );
        Assert.Equal( 12, first.Radius );
        Assert.Equal( new Rgba( 255, 193, 7 ), first.ClickOutline );
        Assert.Equal( 0, first.ClickFill.A );
        s.Advance( 50 );
        s.App.ApplyConfiguration( s.App.State.Config with
        {
            ClickHighlight = new( )
            {
                Enabled = true,
                Radius = 160,
                OutlineThickness = 12,
                DurationMs = duration,
                FillColor = "#12345678",
                OutlineColor = "#abcdef80"
            }
        } );

        s.Advance( duration / 2 - 50 );
        var node = RingNode( s );
        var ring = Assert.IsType<PresentationVisual>( node.Payload );
        Assert.Equal( 100, ring.Radius );
        Assert.Equal( 0.5f, ring.Opacity );
        Assert.Equal( 12, ring.ClickOutlineThickness );
        Assert.Equal( new Rgba( 18, 52, 86, 120 ), ring.ClickFill );
        Assert.Equal( new Rgba( 171, 205, 239, 128 ), ring.ClickOutline );
        Assert.Equal( new Rect2( 188, 188, 412, 412 ), node.Bounds );
        s.Advance( duration / 2 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "click" );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void PenColorChangesExistingRingsWithoutChangingTheirConfiguredAlphas( )
    {
        var config = new AppConfig
        {
            ClickHighlight = new( )
            {
                Enabled = true,
                FillColor = "#12345678",
                OutlineColor = "#abcdef80",
                UsePenColor = true
            }
        };

        var s = Scenario
            .Start( config )
            .Press( 300, 300 )
            .Release( );

        s.Command( CommandNames.SetDrawingColor, "#10203040" );

        Assert.Equal( new Rgba( 16, 32, 48, 120 ), Ring( s ).ClickFill );
        Assert.Equal( new Rgba( 16, 32, 48, 128 ), Ring( s ).ClickOutline );
        s.App.ApplyConfiguration( config with { ClickHighlight = config.ClickHighlight with { UsePenColor = false } } );
        Assert.Equal( new Rgba( 18, 52, 86, 120 ), Ring( s ).ClickFill );
        Assert.Equal( new Rgba( 171, 205, 239, 128 ), Ring( s ).ClickOutline );
    }

    [Fact]
    public void PresenterRingsSurviveUnrelatedReloadsAndDisappearWithoutSavingOnExit( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.TogglePresenterMode );

        s.App.ApplyConfiguration( s.App.State.Config with { ClickHighlight = new( ) { Radius = 80 } } );
        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleClickHighlights ) );
        s.Command( CommandNames.TogglePresenterMode );
        Assert.False( s.App.Widgets.IsChecked( CommandNames.ToggleClickHighlights ) );
        Assert.Empty( s.Effects.OfType<SaveOverlayPreferences>( ) );
    }

    [Theory]
    [InlineData( TestKeys.Space )]
    [InlineData( TestKeys.Enter )]
    public void OverlaySettingsHaveTheirOwnHeadingAndBothTabDirectionsReachClickHighlights( string activation )
    {
        var s = ToolbarGridSupport.Open( TokenNames.Settings );
        Assert.Equal( "Overlay", ToolbarGridSupport.Visual( s, ToolbarGridNames.OverlayHeader ).Label );
        ToolbarGridSupport.FocusByTab( s, CommandIds.PresentToggleClickHighlights );
        s.Key( TestKeys.ShiftTab );
        Assert.Equal( "hud-place:BottomRight", ToolbarGridSupport.Focused( s ) );

        s
            .Key( TestKeys.Tab )
            .Key( activation );

        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleClickHighlights ) );
        Assert.Single( s.Effects.OfType<SaveOverlayPreferences>( ) );
    }

    /// <summary>
    /// A click made while the presentation is still paused, right after the palette closes over the pointer, is timed on the paused clock as
    /// the Laser's ink is: its ring starts as the pause ends and grows on time, rather than waiting as long again as the pause lasted.
    /// </summary>
    [Fact]
    public void AClickDuringAPauseStartsItsRingWhenThePauseEnds( )
    {
        const int Duration = 1000;
        var s = Scenario.Start( Scenario.StillToolbar( new( ) { ClickHighlight = new( ) { Enabled = true, DurationMs = Duration } } ) );
        s.Command( CommandNames.OpenCommandPalette );
        var palette = s
            .App.Build( )
            .First( node => node.Key.Owner.StartsWith( TestNodeNames.Palette, StringComparison.Ordinal ) ).Bounds.Center;

        s.Move( palette.X, palette.Y );
        s.Advance( Duration );
        s
            .Key( TestKeys.Escape )
            .Press( palette.X, palette.Y )
            .Release( );

        s.Advance( Duration / 2 );

        Assert.Equal( 0.5f, Ring( s ).Opacity );
    }

    private static PresentationVisual Ring( Scenario s ) => Assert.IsType<PresentationVisual>( RingNode( s ).Payload );

    private static DisplayNode RingNode( Scenario s ) => Assert.Single( s
        .App.Build( )
        .Where( node => node.Key.Owner == "click" ) );
}
