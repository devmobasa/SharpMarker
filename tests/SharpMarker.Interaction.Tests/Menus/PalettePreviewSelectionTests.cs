using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A palette step previews its rows on the selection. A selected shape without the row's property keeps its look in the preview, as
/// applying the row leaves it, and opening the step never throws on the owner thread, which would hide the overlay.
/// </summary>
public sealed class PalettePreviewSelectionTests
{
    [Fact]
    public void TheStampStepOpensOverSelectedRectanglesAndLeavesThemAsTheyAre( )
    {
        var s = Selected( CommandNames.EnterRectangleMode );
        var shapes = s.Scene.Shapes;

        Browse( s, PaletteCommandNames.Stamp );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Equal( shapes, s.Scene.Shapes );
        Assert.Equal( shapes, Previewed( s ) );
    }

    [Fact]
    public void TheColourStepOpensOverASelectedRedactionAndLeavesItAsItIs( )
    {
        var s = Selected( CommandNames.EnterRedactionMode );
        var shapes = s.Scene.Shapes;

        Browse( s, PaletteCommandNames.Colour );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Equal( shapes, Previewed( s ) );
    }

    [Fact]
    public void TheFontStepOpensOverSelectedRectanglesAndLeavesThemAsTheyAre( )
    {
        var s = Selected( CommandNames.EnterRectangleMode );
        s.App.ConfigureFonts( new( [new( "Face A" ), new( "Face B" )] ) );
        var shapes = s.Scene.Shapes;

        Browse( s, PaletteCommandNames.Font );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Equal( shapes, Previewed( s ) );
    }

    [Fact]
    public void TheStampStepStillPreviewsItsGlyphOnASelectedStamp( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterStampMode )
            .Press( 200, 300 )
            .Release( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 400, 250 )
            .Move( 460, 300 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var stamp = Assert.IsType<StampShape>( s.Scene.Shapes[0] );

        Browse( s, PaletteCommandNames.Stamp );

        var previewed = Previewed( s );
        Assert.Equal( s.Scene.Shapes[1], previewed[1] );
        Assert.NotEqual( stamp.Glyph, Assert.IsType<StampShape>( previewed[0] ).Glyph );
    }

    /// <summary>Two shapes drawn with <paramref name="tool"/> and selected with the Select tool.</summary>
    private static Scenario Selected( string tool )
    {
        var s = Scenario
            .Start( )
            .Command( tool )
            .Press( 200, 250 )
            .Move( 260, 300 )
            .Release( )
            .Press( 400, 250 )
            .Move( 460, 300 )
            .Release( );

        return s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );
    }

    /// <summary>Opens the step as the palette, a menu or the tray runs it, then moves to its second row and waits for its preview.</summary>
    private static void Browse( Scenario s, string step )
    {
        s
            .Command( step )
            .Key( TestKeys.Home )
            .Key( TestKeys.Down )
            .Advance( 80 );
    }

    /// <summary>The shapes as the preview of the focused row shows them, or the scene's when nothing is previewed.</summary>
    private static System.Collections.Immutable.ImmutableArray<Shape> Previewed( Scenario s ) => s.App.State.Preview?.Shapes ?? s.Scene.Shapes;
}
