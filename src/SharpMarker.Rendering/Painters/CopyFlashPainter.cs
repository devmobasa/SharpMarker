using SharpMarker.Interaction.Presentation;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

internal static class CopyFlashPainter
{
    /// <summary>The glow's opacity beside the line's: a faint halo, so the outline shows on light and dark backgrounds alike.</summary>
    private const float CopyFlashGlowShare = 0.35f;

    /// <summary>
    /// The copy flash: the accent line around what was copied inside a fainter glow, both fading with it. Nothing is painted inside the
    /// outline, so a frame of it needs only the bands along its edges.
    /// </summary>
    internal static void Paint( SKCanvas canvas, SKPaint paint, SKColor accent, CopyFlashVisual flash )
    {
        using var builder = new SKPathBuilder( );
        builder.MoveTo( RenderPrimitives.Point( flash.Outline.TopLeft ) );
        builder.LineTo( RenderPrimitives.Point( flash.Outline.TopRight ) );
        builder.LineTo( RenderPrimitives.Point( flash.Outline.BottomRight ) );
        builder.LineTo( RenderPrimitives.Point( flash.Outline.BottomLeft ) );
        builder.Close( );
        using var outline = builder.Detach( );

        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = CopyFlashValues.GlowWidth;
        paint.Color = accent.WithAlpha( FlashAlpha( flash.Opacity * CopyFlashGlowShare ) );
        canvas.DrawPath( outline, paint );
        paint.StrokeWidth = CopyFlashValues.LineWidth;
        paint.Color = accent.WithAlpha( FlashAlpha( flash.Opacity ) );
        canvas.DrawPath( outline, paint );
        paint.Style = SKPaintStyle.Fill;
    }

    private static byte FlashAlpha( float opacity ) => ( byte ) MathF.Round( Math.Clamp( opacity, 0, 1 ) * byte.MaxValue );
}
