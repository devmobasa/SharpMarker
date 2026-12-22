using SharpMarker.Interaction.Presentation;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// The presenter timer's chip. Its phases differ in shape as well as in colour, so they can be told apart without seeing the colours: a
/// ring stands around the last minute, and the whole chip is filled once the time is over.
/// </summary>
internal static class TimerPainter
{
    private const float FontSize = 20;

    private const float Radius = 11;

    private const float RingWidth = 2;

    /// <param name="paint">Holds the colour of the chrome's plates.</param>
    internal static void Paint( SKCanvas canvas, SKRect bounds, TimerVisual timer, ChromeContext context, SKPaint paint )
    {
        if ( timer.Phase == TimerPhase.Over )
        {
            paint.Color = context.Palette.Danger;
        }

        canvas.DrawRoundRect( bounds, Radius, Radius, paint );
        if ( timer.Phase == TimerPhase.LastMinute )
        {
            Ring( canvas, bounds, paint );
        }

        context.Label( canvas, paint, timer.Label, bounds, Ink( timer.Phase, context ), FontSize );
    }

    private static void Ring( SKCanvas canvas, SKRect bounds, SKPaint paint )
    {
        var edge = ChromeContext.Inset( bounds, RingWidth / 2, RingWidth / 2 );
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = RingWidth;
        paint.Color = NoticePainter.WarningInk;
        canvas.DrawRoundRect( edge, Radius - RingWidth / 2, Radius - RingWidth / 2, paint );
        paint.Style = SKPaintStyle.Fill;
    }

    private static SKColor Ink( TimerPhase phase, ChromeContext context ) => phase switch
    {
        TimerPhase.LastMinute => NoticePainter.WarningInk,
        TimerPhase.Over => context.Palette.Panel,
        _ => context.Ink
    };
}
