using SharpMarker.Interaction.Presentation;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>Very large device radii use one reusable tile rather than retaining an unbounded opening raster.</summary>
internal sealed class TiledSpotlightMagnifier : IDisposable
{
    private const int TilePixels = 512;

    private readonly SKBitmap _pixels = new( TilePixels, TilePixels, SKColorType.Bgra8888, SKAlphaType.Premul );

    private readonly SKCanvas _canvas;

    private readonly SKImage _image;

    private readonly SKPaint _mask = new( ) { BlendMode = SKBlendMode.DstIn };

    private readonly SKPaint _clear = new( ) { BlendMode = SKBlendMode.DstOut };

    private readonly SKPaint _add = new( ) { BlendMode = SKBlendMode.Plus };

    private SKShader? _opening;

    private (float Radius, float Feather) _key;

    internal TiledSpotlightMagnifier( )
    {
        _canvas = new( _pixels );
        _image = SKImage.FromPixels( _pixels.Info, _pixels.GetPixels( ), _pixels.RowBytes );
    }

    internal void Paint( SKCanvas target, SKImage source, PresentationVisual visual, float scale, SKMatrix sourceTransform )
    {
        var radius = visual.Radius * scale;
        EnsureOpening( radius, visual.Feather );
        var center = new SKPoint( visual.Position.X * scale, visual.Position.Y * scale );
        using var scope = new CanvasScope( target );
        target.ResetMatrix( );
        var clip = target.DeviceClipBounds;
        var left = Math.Max( clip.Left, ( int ) MathF.Floor( center.X - radius - 1 ) );
        var top = Math.Max( clip.Top, ( int ) MathF.Floor( center.Y - radius - 1 ) );
        var right = Math.Min( clip.Right, ( int ) MathF.Ceiling( center.X + radius + 1 ) );
        var bottom = Math.Min( clip.Bottom, ( int ) MathF.Ceiling( center.Y + radius + 1 ) );
        for ( var y = ( int ) MathF.Floor( top / ( float ) TilePixels ) * TilePixels; y < bottom; y += TilePixels )
        {
            for ( var x = ( int ) MathF.Floor( left / ( float ) TilePixels ) * TilePixels; x < right; x += TilePixels )
            {
                PaintTile( target, source, visual.Magnification, sourceTransform, center, new( x, y ) );
            }
        }
    }

    private void PaintTile( SKCanvas target, SKImage source, float magnification, SKMatrix sourceTransform, SKPoint center, SKPoint origin )
    {
        _canvas.Clear( SKColors.Transparent );
        using ( var sample = new CanvasScope( _canvas ) )
        {
            _canvas.Translate( center.X - origin.X, center.Y - origin.Y );
            _canvas.Scale( magnification );
            _canvas.Translate( -center.X, -center.Y );
            _canvas.Concat( sourceTransform );
            _canvas.DrawImage( source, 0, 0, new SKSamplingOptions( SKFilterMode.Linear ) );
        }

        using ( var mask = new CanvasScope( _canvas ) )
        {
            _canvas.Translate( center.X - origin.X, center.Y - origin.Y );
            _canvas.DrawPaint( _mask );
        }

        _canvas.Flush( );
        using ( var clear = new CanvasScope( target ) )
        {
            target.ClipRect( SKRect.Create( origin.X, origin.Y, TilePixels, TilePixels ) );
            target.Translate( center.X, center.Y );
            target.DrawPaint( _clear );
        }

        target.DrawImage( _image, origin.X, origin.Y, new SKSamplingOptions( ), _add );
    }

    private void EnsureOpening( float radius, float feather )
    {
        if ( _opening is not null && _key == (radius, feather) )
        {
            return;
        }

        ForgetOpening( );

        var solid = MathF.Min( 1 - feather, 1 - 1 / radius );
        _opening = SKShader.CreateRadialGradient( default, radius, [SKColors.White, SKColors.White, SKColors.Transparent],
            [0, solid, 1], SKShaderTileMode.Clamp );
        _mask.Shader = _opening;
        _clear.Shader = _opening;
        _key = (radius, feather);
    }

    private void ForgetOpening( )
    {
        var previous = _opening;
        if ( previous is null )
        {
            return;
        }

        _opening = null;
        _mask.Shader = null;
        _clear.Shader = null;
        previous.Dispose( );
    }

    public void Dispose( )
    {
        ForgetOpening( );

        _mask.Dispose( );
        _clear.Dispose( );
        _add.Dispose( );
        _image.Dispose( );
        _canvas.Dispose( );
        _pixels.Dispose( );
    }
}
