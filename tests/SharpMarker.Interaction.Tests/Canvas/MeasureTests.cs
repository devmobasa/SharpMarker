using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Measure mode is a ruler that captures nothing: a drag or a click on a window measures it in the desktop's logical pixels, the measurement
/// stays until another replaces it, and nothing is drawn.
/// </summary>
public sealed class MeasureTests
{
    [Fact]
    public void MMeasuresADragAndKeepsItUntilTheKeyClosesTheRuler( )
    {
        var s = Scenario.Start( );

        s.PressDefaultKey( CommandNames.ToggleMeasure, "M" );

        Assert.Contains( "measure", s.Surfaces );
        Assert.Contains( s.Effects, effect => effect is SetCursor { Shape: "crosshair" } );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Equal( "Drag to measure or click a window · Esc closes", Ruler( s )
            .Legend );

        s
            .Press( 100, 100 )
            .Move( 300, 250 );

        Assert.Equal( "200 × 150", Ruler( s )
            .Size );

        s
            .Release( )
            .Move( 500, 500 );

        var ruler = Ruler( s );
        Assert.Equal( new Rect2( 100, 100, 300, 250 ), ruler.Region );
        Assert.Equal( "200 × 150", ruler.Size );
        Assert.Equal( new Rect2( 316, 266, 428, 290 ), ruler.SizeBounds );
        Assert.Empty( s.Scene.Shapes );

        s.PressDefaultKey( CommandNames.ToggleMeasure, "M" );

        Assert.DoesNotContain( "measure", s.Surfaces );
        Assert.Contains( s.Effects, effect => effect is SetCursor { Shape: "default" } );
    }

    [Fact]
    public void AClickMeasuresTheWindowUnderItAndADragReplacesTheMeasurement( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleMeasure );

        s.App.ShowPickerWindows( s
            .Effects.OfType<ListWindows>( )
            .Last( )
            .Picker, [new( new( 40, 60, 440, 360 ) ), new( Other )] );

        s.Move( 200, 200 );
        Assert.True( Ruler( s )
            .Window );

        s
            .Press( 200, 200 )
            .Release( );

        // Over a window of another size the click's measurement stays, its size at its corner.
        s.Move( OverOther.X, OverOther.Y );
        Assert.Equal( new Rect2( 40, 60, 440, 360 ), Ruler( s )
            .Region );

        Assert.Equal( "400 × 300", Ruler( s )
            .Size );

        Assert.Equal( new Rect2( 456, 376, 568, 400 ), Ruler( s )
            .SizeBounds );

        s
            .Press( 450, 380 )
            .Move( 470, 430 )
            .Release( )
            .Move( OverOther.X, OverOther.Y );

        Assert.Equal( "20 × 50", Ruler( s )
            .Size );
    }

    /// <summary>A window reaching past the output, or listed at another scale, measures its whole size as the compositor told it.</summary>
    [Fact]
    public void AWindowMeasuresItsWholeSizeNotThePartThisOutputShows( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleMeasure );

        s.App.ShowPickerWindows( s
            .Effects.OfType<ListWindows>( )
            .Last( )
            .Picker, [new( new( 0, 100, 280, 400 ), new( 400, 300 ) ), new( Other, new( 300, 440 ) )] );

        s
            .Press( 100, 200 )
            .Release( )
            .Move( OverOther.X, OverOther.Y );

        Assert.Equal( "400 × 300", Ruler( s )
            .Size );
    }

    [Fact]
    public void AThinDragMeasuresALineInsteadOfTheWindowUnderIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleMeasure );

        s.App.ShowPickerWindows( s
            .Effects.OfType<ListWindows>( )
            .Last( )
            .Picker, [new( new( 40, 60, 440, 360 ) ), new( Other )] );

        s
            .Press( 100, 200 )
            .Move( 300, 202 )
            .Release( )
            .Move( OverOther.X, OverOther.Y );

        Assert.Equal( new Rect2( 100, 200, 300, 202 ), Ruler( s )
            .Region );

        Assert.Equal( "200 × 2", Ruler( s )
            .Size );
    }

    [Fact]
    public void TheRulerStartsWhereThePointerAlreadyIs( )
    {
        var s = Scenario
            .Start( )
            .Move( 200, 200 );

        s.Command( CommandNames.ToggleMeasure );

        s.App.ShowPickerWindows( s
            .Effects.OfType<ListWindows>( )
            .Last( )
            .Picker, [new( new( 40, 60, 440, 360 ) )] );

        Assert.Equal( new Rect2( 40, 60, 440, 360 ), Ruler( s )
            .Region );

        Assert.True( Ruler( s )
            .Window );
    }

    [Fact]
    public void AnOutputThatChangesClosesTheRuler( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleMeasure )
            .Press( 100, 100 )
            .Move( 200, 200 )
            .Release( );

        s.App.ResizeViewport( new( 1024, 768 ) );

        Assert.DoesNotContain( "measure", s.Surfaces );
        Assert.Equal( "Measure closed: the output changed", s.App.State.Notices.Text );
    }

    [Fact]
    public void OnABoardTheRulerMeasuresWithoutAskingForWindowsAndAtZoomInTheBoardsUnits( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ZoomIn );

        s.App.SettleView( );
        var zoom = s.App.State.Viewport.Zoom;
        Assert.True( zoom > 1 );
        var asked = s
            .Effects.OfType<ListWindows>( )
            .Count( );

        s
            .Command( CommandNames.ToggleMeasure )
            .Press( 100, 100 )
            .Move( 100 + 120 * zoom, 100 + 60 * zoom )
            .Release( );

        Assert.Equal( asked, s
            .Effects.OfType<ListWindows>( )
            .Count( ) );

        Assert.Equal( "120 × 60", Ruler( s )
            .Size );
    }

    [Theory]
    [InlineData( "escape" )]
    [InlineData( "right" )]
    public void EscapeOrARightClickClosesTheRuler( string how )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleMeasure );

        _ = how == "escape" ? s.Key( TestKeys.Escape ) : s.Press( 300, 300, button: MouseButton.Right );

        Assert.DoesNotContain( "measure", s.Surfaces );
        Assert.Empty( s.Scene.Shapes );
    }

    /// <summary>A window of another size beside the measured ones; resting over it shows its own size unless a measurement stays.</summary>
    private static readonly Rect2 Other = new( 500, 60, 800, 500 );

    private static readonly Point2 OverOther = new( 650, 300 );

    private static ScreenRegionVisual Ruler( Scenario s ) => Assert.Single( s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<ScreenRegionVisual>( ) );
}
