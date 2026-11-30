using SharpMarker.Interaction.Capture;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>The capture review lightbox: the capture over a checkerboard, the crop and its grips, and the band a cut takes out.</summary>
internal sealed class ReviewPainter( ChromeContext context ) : IDisposable
{
    private const int CheckerCell = 8;

    private static readonly SKColor CutBandFill = new( 13, 20, 36, 122 );

    private static readonly SKColor CutBandEdge = new( 255, 255, 255, 235 );

    private readonly SKPaint _paint = new( ) { IsAntialias = true };

    /// <summary>The capture under review, kept as an immutable image, so each repaint of a crop drag draws its pixels without copying them.</summary>
    private SKImage? _review;

    private ReadOnlyMemory<byte>? _reviewBytes;

    /// <summary>The checkerboard under the capture, recorded for where it lies so that a repaint draws it in one call.</summary>
    private SKPicture? _checkerboard;

    private SKRect _checkerboardFit;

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
            canvas.DrawPicture( Checkerboard( fit ) );
            if ( _review is not null )
            {
                _paint.Color = SKColors.White;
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
    /// The light and dark cells behind a capture's transparent pixels, from the top left of <paramref name="fit"/>, recorded once for where the
    /// capture lies: a repaint replays the same cells in one call instead of one call for each.
    /// </summary>
    private SKPicture Checkerboard( SKRect fit )
    {
        if ( _checkerboard is not null && _checkerboardFit == fit )
        {
            return _checkerboard;
        }

        ForgetCheckerboard( );

        using var recorder = new SKPictureRecorder( );
        using var cell = new SKPaint { IsAntialias = _paint.IsAntialias };
        var canvas = recorder.BeginRecording( SKRect.Create( fit.Left, fit.Top, fit.Width + CheckerCell, fit.Height + CheckerCell ) );
        for ( var y = fit.Top; y < fit.Bottom; y += CheckerCell )
        {
            for ( var x = fit.Left; x < fit.Right; x += CheckerCell )
            {
                var light = ((( int ) ((x - fit.Left) / CheckerCell) + ( int ) ((y - fit.Top) / CheckerCell)) & 1) == 0;
                cell.Color = light ? new( 200, 200, 200 ) : new( 160, 160, 160 );
                canvas.DrawRect( SKRect.Create( x, y, CheckerCell, CheckerCell ), cell );
            }
        }

        _checkerboard = recorder.EndRecording( );
        _checkerboardFit = fit;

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
