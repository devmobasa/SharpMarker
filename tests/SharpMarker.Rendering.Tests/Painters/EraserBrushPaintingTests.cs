using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The pixel eraser's outline under the pointer: a light ring over a dark halo for the round brush, and the same lines round an upright
/// square of the brush's width for Wayscriber's rectangle brush.
/// </summary>
public sealed class EraserBrushPaintingTests
{
    private static readonly Rgba Grey = new( 120, 120, 120 );

    private static readonly SKColor Board = new( 120, 120, 120 );

    [Fact]
    public void TheRectangleBrushHasStablePixels( )
    {
        using var pixels = Paint( EraserShape.Rectangle );

        GoldenTests.Compare( "eraser-brush-rectangle.png", pixels );
    }

    /// <summary>A brush of radius 40 at (200, 150): the square's corner is outlined and the circle's diagonal is not, and the other way round.</summary>
    [Fact]
    public void TheSquareOutlinesItsCornersWhereTheRingOutlinesItsDiagonal( )
    {
        using var square = Paint( EraserShape.Rectangle );
        using var ring = Paint( EraserShape.Round );
        var diagonal = ( int ) MathF.Round( 40 / MathF.Sqrt( 2 ) );

        Assert.True( IsOutlined( square, 240, 190 ), "The square's corner" );
        Assert.True( IsOutlined( square, 240, 150 ), "The square's right edge" );
        Assert.False( IsOutlined( square, 200 + diagonal, 150 + diagonal ), "Inside the square, on the circle's diagonal" );
        Assert.True( IsOutlined( ring, 200 + diagonal, 150 + diagonal ), "The ring's diagonal" );
        Assert.False( IsOutlined( ring, 240, 190 ), "Outside the ring, at the square's corner" );
    }

    private static SKBitmap Paint( EraserShape shape )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var pixels = ComposerTests.Target( );
        var brush = new EraserBrushVisual( new( 200, 150 ), 40, shape );
        var node = new DisplayNode( new( NodeLayer.Presentation, "eraser-brush", 0 ), new( 158, 108, 242, 192 ), NodeSpace.Screen, brush );
        composer.Render( pixels, ComposerTests.Frame( [], node, background: new BoardBackground( Grey ) ), new( new( 400, 300 ) ) );

        return pixels;
    }

    /// <summary>Whether the light line or the dark halo beside it changed a pixel within one of the point from the board.</summary>
    private static bool IsOutlined( SKBitmap pixels, int x, int y )
    {
        for ( var dy = -1; dy <= 1; dy++ )
        {
            for ( var dx = -1; dx <= 1; dx++ )
            {
                if ( Math.Abs( pixels.GetPixel( x + dx, y + dy ).Red - Board.Red ) > 40 )
                {
                    return true;
                }
            }
        }

        return false;
    }
}
