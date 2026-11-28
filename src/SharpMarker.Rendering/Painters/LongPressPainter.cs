using SharpMarker.Interaction.Presentation;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

internal static class LongPressPainter
{
    private const float ProgressStrokeWidthLogicalPx = 3;

    private const float HoldStartDegrees = -90;

    private const float FullCircleDegrees = 360;

    internal static void Paint( SKCanvas canvas, ChromeContext context, SKPaint paint, LongPressVisual ring )
    {
        var center = RenderPrimitives.Point( ring.Center );
        var radius = LongPressRing.FingertipClearanceRadiusLogicalPx;
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = LongPressRing.BackingStrokeWidthLogicalPx;
        paint.Color = context.Panel;
        canvas.DrawCircle( center, radius, paint );

        paint.StrokeWidth = ProgressStrokeWidthLogicalPx;
        paint.Color = context.Palette.TrackInk;
        canvas.DrawCircle( center, radius, paint );

        paint.Color = context.Accent;
        if ( ring.Progress >= 1 )
        {
            canvas.DrawCircle( center, radius, paint );
        }
        else if ( ring.Progress > 0 )
        {
            var bounds = SKRect.Create( center.X - radius, center.Y - radius, radius * 2, radius * 2 );
            canvas.DrawArc( bounds, HoldStartDegrees, ring.Progress * FullCircleDegrees, false, paint );
        }

        paint.Style = SKPaintStyle.Fill;
    }
}
