using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>The Laser's ink: a bright core in the ink's colour inside a fainter glow three times as wide, faded as one by its opacity.</summary>
public sealed class LaserInkPaintingTests
{
    private static readonly SKColor Board = new( 250, 250, 250 );

    [Fact]
    public void TheCoreShowsTheInkColourInsideAFainterGlow( )
    {
        using var target = Render( 1 );

        Assert.Equal( new SKColor( 255, 41, 31 ), target.GetPixel( 200, 150 ) );
        var glow = target.GetPixel( 200, 157 );
        Assert.Equal( 255, glow.Alpha );
        Assert.InRange( glow.Green, 150, 230 );
        Assert.True( glow.Red > glow.Green );
        Assert.Equal( Board, target.GetPixel( 200, 170 ) );
    }

    [Fact]
    public void FadingInkLetsTheBoardShowThrough( )
    {
        using var solid = Render( 1 );
        using var fading = Render( 0.5f );

        var core = fading.GetPixel( 200, 150 );
        Assert.InRange( core.Green, solid.GetPixel( 200, 150 ).Green + 60, Board.Green - 60 );
        Assert.Equal( Board, fading.GetPixel( 200, 170 ) );
    }

    /// <summary>The trail's round caps stay on the trail: chrome painted after it, as a slider's track, keeps its own square ends.</summary>
    [Fact]
    public void ALaserTrailLeavesNoRoundCapsOnLaterChrome( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );
        using var fresh = new ChromePainter( text );
        using var afterTrail = ComposerTests.Target( );
        using var alone = ComposerTests.Target( );
        using var afterCanvas = new SKCanvas( afterTrail );
        using var aloneCanvas = new SKCanvas( alone );
        var trail = new PresentationVisual( PresentationKind.Laser, new( 300, 60 ), 6, 1 ) { Trail = [new( 260, 40 ), new( 280, 50 ), new( 300, 60 )] };
        var slider = new DisplayNode( new( NodeLayer.Chrome, "size", 0 ), new( 20, 120, 200, 160 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Button, "Size", Value: 5, Slider: new( 1, 50, 0.3f, 1, [] ) ) );

        painter.Paint( afterCanvas, new( new( NodeLayer.Presentation, "laser", 0 ), new( 240, 20, 320, 80 ), NodeSpace.Screen, trail ) );
        afterCanvas.Clear( SKColors.Transparent );
        painter.Paint( afterCanvas, slider );
        fresh.Paint( aloneCanvas, slider );

        Assert.Equal( alone.Bytes, afterTrail.Bytes );
    }

    private static SKBitmap Render( float opacity )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var target = ComposerTests.Target( );
        var ink = new PresentationVisual( PresentationKind.LaserInk, new( 100, 150 ), 3, opacity )
        {
            Ink = [[new( 100, 150 ), new( 300, 150 )]],
            InkColor = new Rgba( 255, 41, 31 ),
            InkWidth = 6
        };

        var frame = ComposerTests
            .Frame( [] )
            .Add( new( new( NodeLayer.Presentation, LaserInkValues.Kind, 0 ), new( 80, 130, 320, 170 ), NodeSpace.Screen, ink ) );

        composer.Render( target, frame, new( new( 400, 300 ) ) );

        return target;
    }
}
