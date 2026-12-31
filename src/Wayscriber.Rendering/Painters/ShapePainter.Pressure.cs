using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Interaction.Boards;
using Wayscriber.Interaction.Canvas;

namespace Wayscriber.Rendering.Painters;

public sealed partial class ShapePainter
{
    private void PaintPressure( SKCanvas canvas, CommittedOutput? output, StrokeShape pressure, SKPath path )
    {
        if ( output is { } target && _pressure.TryPaint( canvas, target.Info, pressure, path, _paint.Color, target.Clip ) )
        {
            return;
        }

        // If a full image could not be allocated, a direct fill must still stay inside the cleared pixels.
        output?.Clip?.ApplyToTransformedCanvas( canvas );
        FillPressureInk( canvas, pressure, path );
    }

    /// <summary>Fills a committed pressure stroke's halo, if any, and its ink with the paint's colour, onto what the canvas shows.</summary>
    internal void FillPressureInk( SKCanvas canvas, StrokeShape pressure, SKPath path )
    {
        if ( Colors.Rimmed && Haloed( pressure ) )
        {
            PaintPressureHalo( canvas, pressure, path );
        }

        _paint.Style = SKPaintStyle.Fill;
        canvas.DrawPath( path, _paint );
    }

    /// <summary>
    /// Fills a committed pressure stroke's <paramref name="halo"/>, already resolved, and its ink in <paramref name="color"/> onto a surface
    /// that is transparent where the stroke paints. It looks nothing up, so no image callback runs while the surface is in use, and it sets
    /// the paint it fills with, which a callback that painted with this painter while the halo was looked up may have changed.
    /// </summary>
    internal void FillPressureInkOntoTransparent( SKCanvas canvas, StrokeShape pressure, SKPath path, SKPath? halo, SKColor color )
    {
        _paint.Shader = null;
        _paint.ImageFilter = null;
        _paint.BlendMode = SKBlendMode.SrcOver;
        _paint.Color = color;

        if ( halo is not null )
        {
            DrawHalo( canvas, _paint, pressure, halo, path, ontoTransparent: true );
        }

        _paint.Style = SKPaintStyle.Fill;
        canvas.DrawPath( path, _paint );
    }

    /// <summary>The halo a committed pressure stroke shows now, or null without one.</summary>
    internal SKPath? PressureHaloPath( StrokeShape pressure )
    {
        if ( !Colors.Rimmed || !Haloed( pressure ) )
        {
            return null;
        }

        var (whole, stretches) = _halo.PressureHalo( pressure, Ink( pressure.Style.Stroke ) );

        return whole ? _geometry.PressureHalo( pressure, Colors.Rimmed ) : stretches;
    }

    /// <summary>Where a committed pressure stroke can paint, in its own coordinates: its ink and the reach of its halo, if it has one.</summary>
    internal SKRect PressureBounds( StrokeShape pressure, SKPath path )
    {
        if ( !Colors.Rimmed || !Haloed( pressure ) || path.IsEmpty )
        {
            return path.Bounds;
        }

        var reach = HaloReach( pressure.Style );

        return SKRect.Inflate( path.Bounds, reach, reach );
    }

    /// <summary>Lays the halo, if any, under a committed pressure stroke.</summary>
    private void PaintPressureHalo( SKCanvas canvas, StrokeShape pressure, SKPath outline )
    {
        var halo = PressureHaloPath( pressure );
        if ( halo is not null )
        {
            DrawHalo( canvas, _paint, pressure, halo, outline, ontoTransparent: false );
        }
    }

    /// <summary>
    /// Draws a resolved pressure halo as translucent as the ink, with the ink's <paramref name="outline"/> cut out of it under translucent
    /// ink. The paint is left as it was.
    /// </summary>
    internal void DrawPressureHalo( SKCanvas canvas, SKPaint paint, Shape shape, SKPath halo, SKPath outline ) =>
        DrawHalo( canvas, paint, shape, halo, outline, ontoTransparent: false );

    /// <summary>
    /// Draws a resolved halo as translucent as the ink, with the ink's <paramref name="outline"/> cut out of it under translucent ink. The
    /// paint is left as it was.
    /// </summary>
    private void DrawHalo( SKCanvas canvas, SKPaint paint, Shape shape, SKPath halo, SKPath outline, bool ontoTransparent )
    {
        var color = Ink( shape.Style.Stroke );
        var alpha = StrokeOpacity( shape ) * color.A / 255;
        var saved = (paint.Color, paint.Style, paint.BlendMode);
        paint.Style = SKPaintStyle.Fill;
        paint.Color = RenderPrimitives.Color( InkColors.HaloColor( color ) with { A = InkColors.StrokeHaloAlpha }, alpha );

        // Translucent ink cuts its outline out of the halo in a layer of its own, so what lies beneath stays. A transparent surface has nothing
        // beneath, so it needs none.
        if ( alpha >= 1 )
        {
            canvas.DrawPath( halo, paint );
        }
        else if ( ontoTransparent )
        {
            HaloLayer.DrawCut( canvas, paint, halo, outline );
        }
        else
        {
            HaloLayer.DrawCutInLayer( canvas, paint, halo, outline );
        }

        (paint.Color, paint.Style, paint.BlendMode) = saved;
    }
}
