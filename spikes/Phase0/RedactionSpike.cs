using SkiaSharp;

namespace SharpMarker.Spikes;

internal sealed record RedactionResult(
    int Width,
    int Height,
    double ScratchBlurP95Ms,
    double BackdropBlurP95Ms,
    double PixelateP95Ms,
    bool PartialEqualsFull,
    bool AboveNodesStaySharp,
    bool Passed );

internal static class RedactionSpike
{
    private const int Width = 1400, Height = 1000;

    private static readonly SKRect Region = new( 100, 100, 1300, 900 );

    private static void Below( SKCanvas canvas )
    {
        canvas.Clear( SKColors.White );
        using var paint = new SKPaint( );
        for ( var i = 0; i < 10_000; i++ )
        {
            paint.Color = new SKColor( ( byte ) (i * 13), ( byte ) (i * 29), ( byte ) (i * 47) );
            canvas.DrawRect( i % 100 * 14, i / 100 * 10, 11, 7, paint );
        }
    }

    private static void Redact( SKCanvas canvas, SKRect region, bool pixelate, bool backdrop )
    {
        using var blur = SKImageFilter.CreateBlur( 8, 8, SKShaderTileMode.Clamp );
        if ( backdrop )
        {
            var layer = new SKCanvasSaveLayerRec { Bounds = region, Backdrop = blur };
            canvas.SaveLayer( in layer );
            canvas.Restore( );

            return;
        }

        using var scratch = SKSurface.Create( new SKImageInfo( Width, Height ) );
        Below( scratch.Canvas );
        using var image = scratch.Snapshot( );
        canvas.Save( );
        canvas.ClipRect( region );
        if ( pixelate )
        {
            using var small = SKSurface.Create( new SKImageInfo( 60, 40 ) );
            small.Canvas.DrawImage( image, region, new SKRect( 0, 0, 60, 40 ), new SKSamplingOptions( SKFilterMode.Linear ) );
            using var blocks = small.Snapshot( );
            canvas.DrawImage( blocks, new SKRect( 0, 0, 60, 40 ), region, new SKSamplingOptions( SKFilterMode.Nearest ) );
        }
        else
        {
            using var paint = new SKPaint { ImageFilter = blur };
            canvas.DrawImage( image, 0, 0, new SKSamplingOptions( ), paint );
        }

        canvas.Restore( );
    }

    private static void Above( SKCanvas canvas )
    {
        using var paint = new SKPaint { Color = SKColors.Blue };
        canvas.DrawRect( 600, 450, 40, 40, paint );
    }

    private static SKBitmap Full( SKRect region, bool pixelate )
    {
        using var surface = SKSurface.Create( new SKImageInfo( Width, Height ) );
        Below( surface.Canvas );
        Redact( surface.Canvas, region, pixelate, false );
        Above( surface.Canvas );
        using var image = surface.Snapshot( );

        return SKBitmap.FromImage( image );
    }

    public static RedactionResult Run( )
    {
        using var target = SKSurface.Create( new SKImageInfo( Width, Height ) );
        var scratch = Benchmark.P95( ( ) =>
        {
            Below( target.Canvas );

            Redact( target.Canvas, Region, false, false );
        }, 100 );

        var backdrop = Benchmark.P95( ( ) =>
        {
            Below( target.Canvas );

            Redact( target.Canvas, Region, false, true );
        }, 100 );

        var pixelate = Benchmark.P95( ( ) =>
        {
            Below( target.Canvas );

            Redact( target.Canvas, Region, true, false );
        }, 100 );

        var moved = new SKRect( 120, 100, 1320, 900 );
        var equal = true;
        var above = true;
        foreach ( var mode in new[] { false, true } )
        {
            using var previous = Full( Region, mode );
            using var partial = SKSurface.Create( new SKImageInfo( Width, Height ) );
            partial.Canvas.DrawBitmap( previous, 0, 0, new SKSamplingOptions( ) );
            partial.Canvas.Save( );
            partial.Canvas.ClipRect( new SKRect( 100, 100, 1320, 900 ) );
            Below( partial.Canvas );
            Redact( partial.Canvas, moved, mode, false );
            Above( partial.Canvas );
            partial.Canvas.Restore( );
            using var partialImage = partial.Snapshot( );
            using var pixels = SKBitmap.FromImage( partialImage );
            using var full = Full( moved, mode );
            equal &= pixels.Bytes.SequenceEqual( full.Bytes );
            above &= full.GetPixel( 620, 470 ) == SKColors.Blue;
        }

        Benchmark.Require( equal, "partial repaint equals full repaint for blur and pixelate after moving the redaction" );
        Benchmark.Require( above, "objects above the redaction are not filtered" );

        return new( 1200, 800, scratch, backdrop, pixelate, equal,
            above, scratch < 10 && pixelate < 10 );
    }
}
