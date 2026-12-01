using SharpMarker.Interaction.Capture;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>The capture review lightbox: the capture over a checkerboard, the crop and its grips, and the band a cut takes out.</summary>
internal sealed class ReviewPainter( ChromeContext context ) : IDisposable
{
    private const int CheckerCell = 8;

    private static readonly SKColor LightCell = new( 200, 200, 200 );

    private static readonly SKColor DarkCell = new( 160, 160, 160 );

    private static readonly SKColor CutBandFill = new( 13, 20, 36, 122 );

    private static readonly SKColor CutBandEdge = new( 255, 255, 255, 235 );

    private readonly SKPaint _paint = new( ) { IsAntialias = true };

    /// <summary>The capture under review, kept as an immutable image, so each repaint of a crop drag draws its pixels without copying them.</summary>
    private SKImage? _review;

    private ReadOnlyMemory<byte>? _reviewBytes;

    /// <summary>The checkerboard under the capture, from where it lies, so that a repaint fills it in one draw.</summary>
    private SKShader? _checkerboard;

    private SKPoint _checkerboardOrigin;

    internal void Retain( ReadOnlyMemory<byte>? bytes )
    {
        if ( Nullable.Equals( _reviewBytes, bytes ) )
        {
            return;
        }

        _review?.Dispose( );
        _review = null;
        _reviewBytes = bytes;
        if ( bytes is { } png )
        {
            using var decoded = SKBitmap.Decode( png.Span );
            if ( decoded is null || ( long ) decoded.Width * decoded.Height > 2 * 1024 * 1024 )
            {
                throw new ArgumentException( "Invalid review preview" );
            }

            decoded.SetImmutable( );
            _review = SKImage.FromBitmap( decoded );
        }
    }

    internal void Paint( SKCanvas canvas, SKRect bounds, ReviewVisual review )
    {
        context.ResetPaint( _paint );
        _paint.Color = new SKColor( 0, 0, 0, 210 );
        canvas.DrawRect( bounds, _paint );
        var fit = RenderPrimitives.Rect( review.ImageBounds );
        using ( var scope = new CanvasScope( canvas ) )
        {
            canvas.ClipRect( fit );
            _paint.Color = SKColors.White;
            _paint.Shader = Checkerboard( fit );
            canvas.DrawRect( fit, _paint );
            _paint.Shader = null;
            if ( _review is not null )
            {
                canvas.DrawImage( _review, fit, new SKSamplingOptions( SKFilterMode.Linear ), _paint );
            }
        }

        var crop = RenderPrimitives.Rect( review.CropBounds );
        if ( review.DimTrim )
        {
            _paint.Color = new SKColor( 0, 0, 0, 150 );
            canvas.DrawRect( new SKRect( fit.Left, fit.Top, fit.Right, crop.Top ), _paint );
            canvas.DrawRect( new SKRect( fit.Left, crop.Bottom, fit.Right, fit.Bottom ), _paint );
            canvas.DrawRect( new SKRect( fit.Left, crop.Top, crop.Left, crop.Bottom ), _paint );
            canvas.DrawRect( new SKRect( crop.Right, crop.Top, fit.Right, crop.Bottom ), _paint );
        }

        _paint.Color = SKColors.White;
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 2;
        canvas.DrawRect( crop, _paint );
        _paint.Style = SKPaintStyle.Fill;
        DrawCutBand( canvas, review );
        if ( review.CropLocked )
        {
            return;
        }

        ReadOnlySpan<SKPoint> grips = stackalloc SKPoint[]
        {
            new( crop.Left, crop.Top ), new( crop.MidX, crop.Top ), new( crop.Right, crop.Top ), new( crop.Right, crop.MidY ),
            new( crop.Right, crop.Bottom ), new( crop.MidX, crop.Bottom ), new( crop.Left, crop.Bottom ), new( crop.Left, crop.MidY )
        };

        foreach ( var point in grips )
        {
            canvas.DrawRect( SKRect.Create( point.X - 3, point.Y - 3, 6, 6 ), _paint );
        }
    }

    /// <summary>
    /// The light and dark cells behind a capture's transparent pixels, a light one at the top left of <paramref name="fit"/>: one tile of two
    /// cells each way, repeated, so a repaint fills the capture's area in one draw however many cells it holds. Cell edges stay sharp: where
    /// one falls between two pixels, the antialiased cells this replaces blended it.
    /// </summary>
    private SKShader Checkerboard( SKRect fit )
    {
        if ( _checkerboard is not null && _checkerboardOrigin == fit.Location )
        {
            return _checkerboard;
        }

        ForgetCheckerboard( );

        using var tile = new SKBitmap( 2 * CheckerCell, 2 * CheckerCell );
        using ( var canvas = new SKCanvas( tile ) )
        {
            using var dark = new SKPaint { Color = DarkCell };
            canvas.Clear( LightCell );
            canvas.DrawRect( SKRect.Create( CheckerCell, 0, CheckerCell, CheckerCell ), dark );
            canvas.DrawRect( SKRect.Create( 0, CheckerCell, CheckerCell, CheckerCell ), dark );
        }

        using var image = SKImage.FromBitmap( tile );
        _checkerboard = image.ToShader( SKShaderTileMode.Repeat, SKShaderTileMode.Repeat, new SKSamplingOptions( SKFilterMode.Nearest ),
            SKMatrix.CreateTranslation( fit.Left, fit.Top ) );

        _checkerboardOrigin = fit.Location;

        return _checkerboard;
    }

    private void ForgetCheckerboard( )
    {
        var previous = _checkerboard;
        _checkerboard = null;
        previous?.Dispose( );
    }

    private void DrawCutBand( SKCanvas canvas, ReviewVisual review )
    {
        if ( review.CutBand is not { } band )
        {
            return;
        }

        _paint.Color = CutBandFill;
        canvas.DrawRect( RenderPrimitives.Rect( band ), _paint );
        _paint.Color = CutBandEdge;
        _paint.StrokeWidth = 1;
        if ( review.CutRows )
        {
            canvas.DrawLine( band.Left, band.Top + .5f, band.Right, band.Top + .5f, _paint );
            canvas.DrawLine( band.Left, band.Bottom - .5f, band.Right, band.Bottom - .5f, _paint );
        }
        else
        {
            canvas.DrawLine( band.Left + .5f, band.Top, band.Left + .5f, band.Bottom, _paint );
            canvas.DrawLine( band.Right - .5f, band.Top, band.Right - .5f, band.Bottom, _paint );
        }

        _paint.Color = SKColors.White;
    }

    public void Dispose( )
    {
        _review?.Dispose( );
        ForgetCheckerboard( );
        _paint.Dispose( );
    }
}
