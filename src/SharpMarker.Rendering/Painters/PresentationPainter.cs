using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Presentation;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// Presenting: the laser pointer and its trail, the Laser's ink, the spotlight with its cached opening, click rings, and the eraser's
/// brush outline.
/// </summary>
internal sealed class PresentationPainter( ChromeContext context ) : IDisposable
{
    private const byte LaserTrailAlpha = 140;

    private readonly SKPaint _paint = new( ) { IsAntialias = true };

    private SKImage? _spotlight;

    private (float Radius, byte Alpha, float Scale, float Feather) _spotlightKey;

    private SKShader? _largeSpotlightFeather;

    private (float Radius, float Opacity, float Feather) _largeSpotlightKey;

    internal void Paint( SKCanvas canvas, SKRect bounds, PresentationVisual visual )
    {
        context.ResetPaint( _paint );
        if ( visual.Kind == PresentationKind.LaserInk )
        {
            LaserInk( canvas, visual );

            return;
        }

        if ( visual is { Kind: PresentationKind.Laser, Trail.IsEmpty: false } )
        {
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeCap = SKStrokeCap.Round;
            _paint.StrokeWidth = 4;
            for ( var index = 1; index < visual.Trail.Length; index++ )
            {
                _paint.Color = new SKColor( 255, 35, 45, TrailAlpha( visual, index ) );
                canvas.DrawLine( RenderPrimitives.Point( visual.Trail[index - 1] ), RenderPrimitives.Point( visual.Trail[index] ), _paint );
            }
        }

        if ( visual.Kind == PresentationKind.Spotlight )
        {
            if ( CanCacheSpotlight( visual, canvas.TotalMatrix.ScaleX ) )
            {
                Spotlight( canvas, bounds, visual );

                return;
            }

            if ( visual.Feather > 0 )
            {
                LargeSpotlightFeather( canvas, bounds, visual );

                return;
            }

            using var builder = new SKPathBuilder { FillType = SKPathFillType.EvenOdd };
            builder.AddRect( bounds );
            builder.AddCircle( visual.Position.X, visual.Position.Y, visual.Radius );
            using var path = builder.Detach( );
            _paint.Color = new SKColor( 0, 0, 0, ( byte ) MathF.Round( visual.Opacity * 255 ) );
            canvas.DrawPath( path, _paint );

            return;
        }

        if ( visual.Kind != PresentationKind.Laser )
        {
            ClickHighlight( canvas, visual );

            return;
        }

        _paint.Color = new SKColor( 255, 45, 55, ( byte ) MathF.Round( visual.Opacity * 230 ) );
        _paint.Style = SKPaintStyle.Fill;
        _paint.StrokeWidth = 4;
        canvas.DrawCircle( visual.Position.X, visual.Position.Y, visual.Radius, _paint );
        _paint.Color = SKColors.White.WithAlpha( ( byte ) MathF.Round( visual.Opacity * 255 ) );
        canvas.DrawCircle( visual.Position.X, visual.Position.Y, visual.Radius * 0.3f, _paint );
    }

    /// <summary>The trail grows fainter toward its tail, or stays solid with reduced motion, each point until it goes.</summary>
    private static byte TrailAlpha( PresentationVisual visual, int index )
    {
        if ( !visual.TrailFades )
        {
            return LaserTrailAlpha;
        }

        return ( byte ) (LaserTrailAlpha * index / visual.Trail.Length);
    }

    private void ClickHighlight( SKCanvas canvas, PresentationVisual visual )
    {
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = ClickColor( visual.ClickFill, visual.Opacity );
        canvas.DrawCircle( visual.Position.X, visual.Position.Y, visual.Radius, _paint );

        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = visual.ClickOutlineThickness;
        _paint.Color = ClickColor( visual.ClickOutline, visual.Opacity );
        canvas.DrawCircle( visual.Position.X, visual.Position.Y, visual.Radius, _paint );
    }

    private static SKColor ClickColor( Rgba color, float opacity ) =>
        new( color.R, color.G, color.B, ( byte ) MathF.Round( color.A * opacity ) );

    /// <summary>
    /// A dark halo under a light ring keeps the brush outline visible on any board, image or desktop; the rectangle brush draws an upright
    /// square the same way.
    /// </summary>
    internal void EraserBrush( SKCanvas canvas, EraserBrushVisual brush )
    {
        context.ResetPaint( _paint );
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 3;
        _paint.Color = new SKColor( 0, 0, 0, 140 );
        BrushOutline( canvas, brush );
        _paint.StrokeWidth = 1.25f;
        _paint.Color = new SKColor( 255, 255, 255, 230 );
        BrushOutline( canvas, brush );
    }

    private void BrushOutline( SKCanvas canvas, EraserBrushVisual brush )
    {
        if ( brush.Shape == EraserShape.Rectangle )
        {
            var side = brush.Radius * 2;
            canvas.DrawRect( brush.Center.X - brush.Radius, brush.Center.Y - brush.Radius, side, side, _paint );

            return;
        }

        canvas.DrawCircle( brush.Center.X, brush.Center.Y, brush.Radius, _paint );
    }

    // One retained mask is at most 16 MiB; larger spotlights keep the full-frame path.
    internal static bool CanCacheSpotlight( PresentationVisual visual, float scale ) =>
        SpotlightMask.CanCache( visual, scale );

    private void Spotlight( SKCanvas canvas, SKRect bounds, PresentationVisual visual )
    {
        var matrix = canvas.TotalMatrix;
        var scale = matrix.ScaleX;
        var alpha = ( byte ) MathF.Round( visual.Opacity * 255 );
        var key = (visual.Radius, alpha, scale, visual.Feather);
        if ( _spotlight is null || _spotlightKey != key )
        {
            // Forgotten before the rebuild, so one that throws leaves no disposed image under the old key.
            _spotlight?.Dispose( );
            _spotlight = null;
            var side = ( int ) MathF.Ceiling( visual.Radius * scale * 2 ) + SpotlightMask.PaddingPixels;
            using var surface = SKSurface.Create( new SKImageInfo( side, side, SKColorType.Bgra8888, SKAlphaType.Premul ) );
            if ( surface is null )
            {
                throw new InvalidOperationException( "Unable to allocate a spotlight surface." );
            }

            surface.Canvas.Clear( new SKColor( 0, 0, 0, alpha ) );
            if ( visual.Feather == 0 )
            {
                using var clear = new SKPaint { IsAntialias = true, BlendMode = SKBlendMode.Clear };
                surface.Canvas.DrawCircle( side / 2f, side / 2f, visual.Radius * scale, clear );
            }
            else
            {
                using var opening = SpotlightMask.Create( side, visual.Radius * scale, visual.Feather );
                using var clear = new SKPaint { BlendMode = SKBlendMode.DstOut };
                surface.Canvas.DrawImage( opening, 0, 0, new SKSamplingOptions( ), clear );
            }

            _spotlight = surface.Snapshot( );
            _spotlightKey = key;
        }

        // Rasterize the edge once, outside the varying damage clip. Integer device placement
        // gives the same coverage when only a portion of the dimmed overlay is recomposited.
        using var scope = new CanvasScope( canvas );
        var center = matrix.MapPoint( visual.Position.X, visual.Position.Y );
        var left = MathF.Round( center.X - _spotlight.Width / 2f );
        var top = MathF.Round( center.Y - _spotlight.Height / 2f );
        canvas.ResetMatrix( );
        var hole = SKRect.Create( left, top, _spotlight.Width, _spotlight.Height );
        using ( var outside = new CanvasScope( canvas ) )
        {
            canvas.ClipRect( hole, SKClipOperation.Difference );
            _paint.Color = new SKColor( 0, 0, 0, alpha );
            canvas.DrawRect( matrix.MapRect( bounds ), _paint );
        }

        canvas.DrawImage( _spotlight, left, top, new SKSamplingOptions( ) );
    }

    private void LargeSpotlightFeather( SKCanvas canvas, SKRect bounds, PresentationVisual visual )
    {
        var key = (visual.Radius, visual.Opacity, visual.Feather);
        if ( _largeSpotlightFeather is null || _largeSpotlightKey != key )
        {
            ForgetLargeSpotlightFeather( );

            var dim = new SKColor( 0, 0, 0, ( byte ) MathF.Round( visual.Opacity * 255 ) );
            _largeSpotlightFeather = SKShader.CreateRadialGradient( default, visual.Radius, [SKColors.Transparent, SKColors.Transparent, dim],
                [0, 1 - visual.Feather, 1], SKShaderTileMode.Clamp );
            _largeSpotlightKey = key;
        }

        using var scope = new CanvasScope( canvas );
        canvas.Translate( visual.Position.X, visual.Position.Y );
        _paint.Shader = _largeSpotlightFeather;
        bounds.Offset( -visual.Position.X, -visual.Position.Y );
        canvas.DrawRect( bounds, _paint );
        _paint.Shader = null;
    }

    private void ForgetLargeSpotlightFeather( )
    {
        var previous = _largeSpotlightFeather;
        if ( previous is null )
        {
            return;
        }

        _largeSpotlightFeather = null;
        _paint.Shader = null;
        previous.Dispose( );
    }

    /// <summary>
    /// The Laser's ink: a translucent glow three times the core's width under a bright core, both rounded and faded together by the
    /// group's opacity.
    /// </summary>
    private void LaserInk( SKCanvas canvas, PresentationVisual visual )
    {
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeCap = SKStrokeCap.Round;
        _paint.StrokeJoin = SKStrokeJoin.Round;
        try
        {
            BuildLaserPaths( visual );
            InkLayer( canvas, visual, visual.InkWidth * LaserInkValues.GlowScale, 0.3f );
            InkLayer( canvas, visual, visual.InkWidth, 1 );
        }
        finally
        {
            ForgetLaserPaths( );
        }

        _paint.StrokeCap = SKStrokeCap.Butt;
        _paint.StrokeJoin = SKStrokeJoin.Miter;
    }

    /// <summary>The paths of the ink's strokes of more than one point, built once for both layers of a paint; none for a single point.</summary>
    private readonly List<SKPath?> _laserPaths = [];

    private void BuildLaserPaths( PresentationVisual visual )
    {
        foreach ( var stroke in visual.Ink )
        {
            if ( stroke.Length == 1 )
            {
                _laserPaths.Add( null );

                continue;
            }

            using var builder = new SKPathBuilder( );
            builder.MoveTo( RenderPrimitives.Point( stroke[0] ) );
            for ( var index = 1; index < stroke.Length; index++ )
            {
                builder.LineTo( RenderPrimitives.Point( stroke[index] ) );
            }

            _laserPaths.Add( builder.Detach( ) );
        }
    }

    private void ForgetLaserPaths( )
    {
        foreach ( var path in _laserPaths )
        {
            path?.Dispose( );
        }

        _laserPaths.Clear( );
    }

    private void InkLayer( SKCanvas canvas, PresentationVisual visual, float width, float alpha )
    {
        var color = visual.InkColor;
        _paint.StrokeWidth = width;
        _paint.Color = new SKColor( color.R, color.G, color.B, ( byte ) MathF.Round( color.A * alpha * visual.Opacity ) );
        for ( var index = 0; index < visual.Ink.Length; index++ )
        {
            if ( _laserPaths[index] is { } path )
            {
                canvas.DrawPath( path, _paint );
            }
            else
            {
                canvas.DrawPoint( RenderPrimitives.Point( visual.Ink[index][0] ), _paint );
            }
        }
    }

    public void Dispose( )
    {
        _spotlight?.Dispose( );
        ForgetLargeSpotlightFeather( );
        _paint.Dispose( );
    }
}
