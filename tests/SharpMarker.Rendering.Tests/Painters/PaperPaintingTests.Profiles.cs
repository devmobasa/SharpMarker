using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed partial class PaperPaintingTests
{
    /// <summary>Print shows a blackboard as paper, and its grid then darkens the paper instead of lightening chalk.</summary>
    [Fact]
    public void PrintShowsADarkBoardsPaperInDarkInk( )
    {
        using var printed = Render( Board( PaperKind.Grid, Black ), colors: InkColors.Print );

        var paper = printed.GetPixel( 20, 20 );
        Assert.True( paper.Red > 200, "Print shows the board as paper" );
        Assert.True( Darkest( printed, 40, 20 ) < paper.Red - 10 );
    }

    [Fact]
    public void PaperGoesOverATranslucentBoardAsGiven( )
    {
        using var pixels = Render( Board( PaperKind.Grid, White with { A = 128 } ) );

        Assert.Equal( 128, pixels.GetPixel( 20, 20 )
            .Alpha );

        Assert.True( pixels.GetPixel( 40, 20 )
                         .Alpha >
                     128 ||
                     pixels.GetPixel( 39, 20 )
                         .Alpha >
                     128 );
    }

    /// <summary>
    /// Paper finer than four device pixels, as in a small thumbnail, is left out, and so are dots less than a pixel across; coarser paper
    /// shows.
    /// </summary>
    [Fact]
    public void PaperTooFineToSeeIsLeftOut( )
    {
        using var fine = Scaled( Board( PaperKind.Grid, spacing: 8 ), 0.45f );
        using var tinyDots = Scaled( Board( PaperKind.Dots, spacing: 40 ), 0.35f );
        using var lines = Scaled( Board( PaperKind.Grid, spacing: 8 ), 0.55f );
        using var dots = Scaled( Board( PaperKind.Dots, spacing: 8 ), 0.55f );

        Assert.All( fine.Pixels, pixel => Assert.Equal( new SKColor( 250, 250, 250 ), pixel ) );
        Assert.All( tinyDots.Pixels, pixel => Assert.Equal( new SKColor( 250, 250, 250 ), pixel ) );
        Assert.Contains( lines.Pixels, pixel => pixel.Red < 250 );
        Assert.Contains( dots.Pixels, pixel => pixel.Red < 250 );
    }

    private static SKBitmap Scaled( Backdrop board, float scale )
    {
        var pixels = new SKBitmap( 100, 100, SKColorType.Rgba8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( pixels );
        canvas.Scale( scale );
        BoardPainter.Paint( canvas, board );

        return pixels;
    }

    private static Backdrop Board( PaperKind kind, Rgba? color = null, int spacing = 40 ) =>
        Backdrop.Of( BoardLook.Solid( color ?? White ) with { Paper = new( kind, spacing ) }, new InheritBackground( ) );

    private static SKBitmap Render( Backdrop backdrop, Viewport? viewport = null, float scale = 1, InkColors? colors = null, byte[]? assets = null )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => assets is { } bytes ? new ReadOnlyMemory<byte>( bytes ) : null,
            colors: colors is null ? null : ( ) => colors );

        var view = viewport ?? new Viewport( new( 400, 300 ) );
        var pixels = new SKBitmap( ( int ) MathF.Round( view.Size.Width * scale ), ( int ) MathF.Round( view.Size.Height * scale ), SKColorType.Rgba8888,
            SKAlphaType.Premul );

        composer.Render( pixels, ComposerTests.Frame( [], backdrop: backdrop ), view, scale );

        return pixels;
    }

    /// <summary>
    /// A board painted at <paramref name="scale"/> with board point (x, y) at the canvas's origin, over a canvas 2600 by 1400, the whole of it
    /// or only <paramref name="part"/>, its paper repeated from a tile where it would be, or drawn line by line.
    /// </summary>
    private static SKBitmap Painted( Backdrop board, float scale, float x, float y, SKRectI? part, bool repeat = true )
    {
        var pixels = new SKBitmap( 2600, 1400, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( pixels );
        if ( part is { } clip )
        {
            canvas.ClipRect( SKRect.Create( clip.Left, clip.Top, clip.Width, clip.Height ) );
        }

        canvas.Scale( scale );
        canvas.Translate( -x, -y );
        BoardPainter.Paint( canvas, board, repeat: repeat );

        return pixels;
    }

    /// <summary>
    /// The pixels repeat every <paramref name="period"/> across and down, as a grid with no seam does: across over every row checked, and
    /// down too where the frame is taller than a period. It must hold more than one period across.
    /// </summary>
    private static void AssertPeriodic( SKBitmap pixels, int period, int width, int height )
    {
        Assert.True( width > period, "The frame must hold more than a period across" );
        for ( var y = 0; y < height; y += 7 )
        {
            for ( var x = 0; x < width - period; x++ )
            {
                Assert.Equal( pixels.GetPixel( x, y ), pixels.GetPixel( x + period, y ) );
            }
        }

        for ( var y = 0; y < height - period; y += 7 )
        {
            for ( var x = 0; x < width; x += 3 )
            {
                Assert.Equal( pixels.GetPixel( x, y ), pixels.GetPixel( x, y + period ) );
            }
        }
    }

    /// <summary>The mean red of a 32-pixel block.</summary>
    private static double Mean( SKBitmap pixels, int left, int top ) =>
        Enumerable
            .Range( top, 32 )
            .SelectMany( y => Enumerable
                .Range( left, 32 )
                .Select( x => ( double ) pixels.GetPixel( x, y )
                    .Red ) )
            .Average( );

    /// <summary>The darkest red in the pixel and its neighbours, as a one-pixel line falls across two columns or rows.</summary>
    private static int Darkest( SKBitmap pixels, int x, int y ) => Around( pixels, x, y )
        .Min( );

    private static int Lightest( SKBitmap pixels, int x, int y ) => Around( pixels, x, y )
        .Max( );

    private static IEnumerable<int> Around( SKBitmap pixels, int x, int y ) =>
        from dx in new[] { -1, 0, 1 }
        from dy in new[] { -1, 0, 1 }
        where x + dx >= 0 && y + dy >= 0 && x + dx < pixels.Width && y + dy < pixels.Height
        select ( int ) pixels.GetPixel( x + dx, y + dy ).Red;
}
