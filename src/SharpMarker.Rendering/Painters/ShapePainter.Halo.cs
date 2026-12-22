using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// The contrasting halo under pen strokes and shapes, as the view in <see cref="InkColors"/> asks for it: black under light ink and white
/// under dark ink, as text halos are, a little wider than the stroke. On, every pen stroke, line, arrow and shape has one. Auto draws it
/// where the ink is hard to see over what lies beneath: over a board, the whole shape or none, by its ink against the board; over a picture
/// or a frozen desktop, the stretches of the shape where the pixels beside it are close to its ink; over the live desktop, whose pixels are
/// unknown, everywhere, as On does. Highlighters, text, which has a halo of its own, callouts, images and redactions have none, and the ink
/// itself never changes.
/// </summary>
public sealed partial class ShapePainter
{
    /// <summary>Whether a shape can have a halo: pen strokes, lines, arrows and shapes.</summary>
    internal static bool Haloed( Shape shape ) =>
        shape is StrokeShape { Kind: StrokeKind.Pen } or LineShape or ArrowShape or RectangleShape or EllipseShape or PolygonShape;

    /// <summary>How far a halo reaches beyond the stroke: three tenths of its width, from 1.5 to 4 units.</summary>
    internal static float HaloReach( Style style ) => Math.Clamp( style.Width * 0.3f, 1.5f, 4 );

    /// <summary>How far beyond a shape's own reach its painted bounds go for the halo it may have now.</summary>
    internal float HaloPadding( Shape shape ) => Colors.Rimmed && Haloed( shape ) ? HaloReach( shape.Style ) : 0;

    /// <summary>Lays the halo, if any, under a shape about to be painted, where <see cref="HaloSampler.Shift"/> has it drawn.</summary>
    private void PaintHalo( SKCanvas canvas, Shape shape, SKPath path )
    {
        if ( !Colors.Rimmed || !Haloed( shape ) )
        {
            return;
        }

        var ink = Ink( shape.Style.Stroke );
        if ( _halo.HaloPath( shape, path, ink ) is { } halo )
        {
            DrawHalo( canvas, _paint, shape, path, halo, ink, shape is StrokeShape { Points.Length: 1 } dot ? dot.Points[0] : null );
        }
    }

    /// <summary>
    /// Draws a halo, <paramref name="halo"/> being a shape's whole path or stretches of it, in the halo colour for its ink, reaching beyond the
    /// stroke on each side, or round a dot, as translucent as the ink. Under ink that lets anything through, by its opacity, its colour's alpha
    /// or a translucent fill, it is drawn in a layer with the ink's coverage cut out, so the ink shows over what is beneath as it would without
    /// one, not over the halo through it. The paint is left as it was.
    /// </summary>
    internal void DrawHalo( SKCanvas canvas, SKPaint paint, Shape shape, SKPath path, SKPath halo, Rgba ink, Point2? dot )
    {
        var alpha = StrokeOpacity( shape ) * ink.A / 255;
        if ( alpha <= 0 )
        {
            return;
        }

        var reach = HaloReach( shape.Style );
        var through = alpha < 1 || shape.Style.Fill is { A: < 255 } && shape is RectangleShape or EllipseShape or PolygonShape;
        var (color, cap, style) = (paint.Color, paint.StrokeCap, paint.Style);
        paint.Style = dot is null ? SKPaintStyle.Stroke : SKPaintStyle.Fill;
        paint.StrokeWidth = shape is ArrowShape ? 2 * reach : shape.Style.Width + 2 * reach;
        paint.StrokeCap = ReferenceEquals( halo, path ) ? cap : SKStrokeCap.Round;
        paint.Color = RenderPrimitives.Color( InkColors.HaloColor( ink ) with { A = InkColors.StrokeHaloAlpha }, alpha );
        if ( through )
        {
            canvas.SaveLayer( HaloLayer.Area( shape, halo, dot, paint.StrokeWidth ), null );
        }

        if ( dot is { } at )
        {
            canvas.DrawCircle( at.X, at.Y, shape.Style.Width / 2 + reach, paint );
        }
        else
        {
            canvas.DrawPath( halo, paint );
        }

        if ( through )
        {
            // The ink's own caps cut the rim out, square ones too, whatever cap the rim's stretches were drawn with.
            paint.BlendMode = SKBlendMode.DstOut;
            paint.Color = SKColors.Black;
            paint.StrokeCap = cap;
            PaintCoverage( canvas, paint, shape, path, dot );
            paint.BlendMode = SKBlendMode.SrcOver;
            canvas.Restore( );
        }

        (paint.Color, paint.StrokeCap, paint.Style) = (color, cap, style);
        paint.StrokeWidth = shape.Style.Width;
    }

    /// <summary>Paints what a shape covers, its fill and its stroke, in the paint's colour and blend.</summary>
    private static void PaintCoverage( SKCanvas canvas, SKPaint paint, Shape shape, SKPath path, Point2? dot )
    {
        if ( dot is { } at )
        {
            paint.Style = SKPaintStyle.Fill;
            canvas.DrawCircle( at.X, at.Y, shape.Style.Width / 2, paint );

            return;
        }

        var filled = shape is ArrowShape || shape.Style.Fill is not null && shape is RectangleShape or EllipseShape or PolygonShape;
        if ( filled )
        {
            paint.Style = SKPaintStyle.Fill;
            canvas.DrawPath( path, paint );
        }

        if ( shape is not ArrowShape )
        {
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = shape.Style.Width;
            canvas.DrawPath( path, paint );
        }
    }
}
