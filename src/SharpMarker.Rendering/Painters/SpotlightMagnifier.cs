using SharpMarker.Interaction.Presentation;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// Reuses a small raster and its opening mask. The shared pixel image is read only by the software composer, after its canvas finishes;
/// it never enters a GPU image cache. No snapshots or native objects are made as the pointer moves.
/// </summary>
internal sealed class SpotlightMagnifier : IDisposable
{
    private readonly SKPaint _replace = new( ) { BlendMode = SKBlendMode.Src };

    private readonly SKPaint _mask = new( ) { BlendMode = SKBlendMode.DstIn };

    private readonly SKPaint _clear = new( ) { BlendMode = SKBlendMode.DstOut };

    private readonly SKPaint _add = new( ) { BlendMode = SKBlendMode.Plus };

    private readonly SpotlightSampler _sampler = new( );

    private SKBitmap? _pixels;

    private SKCanvas? _canvas;

    private SKImage? _image;

    private SKImage? _opening;

    private SKPixmap? _openingPixels;

    /// <summary>What the raster and its mask were built for; null while none is built, so a build that throws is made again.</summary>
    private (float Radius, float Feather, float Scale)? _key;

    private TiledSpotlightMagnifier? _tiled;

    internal void Paint( SKCanvas target, SKImage source, PresentationVisual visual, float scale, SKMatrix sourceTransform, bool opaque = false )
    {
        if ( visual.Magnification <= 1 )
        {
            return;
        }

        if ( !SpotlightMask.CanCache( visual, scale ) )
        {
            _tiled ??= new( );
            _tiled.Paint( target, source, visual, scale, sourceTransform );

            return;
        }

        Ensure( visual, scale );
        var center = new SKPoint( visual.Position.X * scale, visual.Position.Y * scale );
        var half = _pixels!.Width / 2f;
        var left = MathF.Round( center.X - half );
        var top = MathF.Round( center.Y - half );
        SampleOpening( source, visual.Magnification, sourceTransform, center, new( left, top ) );
        _canvas!.Flush( );
        using var destination = new CanvasScope( target );
        target.ResetMatrix( );
        if ( opaque )
        {
            target.DrawImage( _image, left, top, new SKSamplingOptions( ) );

            return;
        }

        target.DrawImage( _opening, left, top, new SKSamplingOptions( ), _clear );
        target.DrawImage( _image, left, top, new SKSamplingOptions( ), _add );
    }

    private void SampleOpening( SKImage source, float magnification, SKMatrix sourceTransform, SKPoint center, SKPoint origin )
    {
        var lens = SKMatrix.CreateScaleTranslation( magnification, magnification,
            center.X * (1 - magnification) - origin.X, center.Y * (1 - magnification) - origin.Y );
        var transform = SKMatrix.Concat( lens, sourceTransform );
        if ( !transform.TryInvert( out var inverse ) )
        {
            return;
        }

        var destination = SKRect.Create( _pixels!.Width, _pixels.Height );
        var sampled = inverse.MapRect( destination );
        if ( _openingPixels is not null && _sampler.TrySample( source, _pixels, sampled, _openingPixels ) )
        {
            return;
        }

        _canvas!.Clear( SKColors.Transparent );
        _canvas.DrawImage( source, sampled, destination, new SKSamplingOptions( SKFilterMode.Linear ), _replace );
        _canvas.DrawImage( _opening, 0, 0, new SKSamplingOptions( ), _mask );
    }

    private void Ensure( PresentationVisual visual, float scale )
    {
        var key = (visual.Radius, visual.Feather, scale);
        if ( _key == key )
        {
            return;
        }

        ReleasePixels( );
        var side = ( int ) MathF.Ceiling( visual.Radius * scale * 2 ) + SpotlightMask.PaddingPixels;
        _pixels = new SKBitmap( side, side, SKColorType.Bgra8888, SKAlphaType.Premul );
        _canvas = new( _pixels );
        _image = SKImage.FromPixels( _pixels.Info, _pixels.GetPixels( ), _pixels.RowBytes );
        _opening = SpotlightMask.Create( side, visual.Radius * scale, visual.Feather );
        _openingPixels = _opening.PeekPixels( );
        _key = key;
    }

    /// <summary>Disposes the raster and its mask, and forgets them and their key, so nothing disposed is used again if the next build throws.</summary>
    private void ReleasePixels( )
    {
        _key = null;
        _openingPixels?.Dispose( );
        _opening?.Dispose( );
        _image?.Dispose( );
        _canvas?.Dispose( );
        _pixels?.Dispose( );
        _openingPixels = null;
        _opening = null;
        _image = null;
        _canvas = null;
        _pixels = null;
    }

    public void Dispose( )
    {
        ReleasePixels( );
        _tiled?.Dispose( );
        _sampler.Dispose( );
        _replace.Dispose( );
        _mask.Dispose( );
        _clear.Dispose( );
        _add.Dispose( );
    }
}
