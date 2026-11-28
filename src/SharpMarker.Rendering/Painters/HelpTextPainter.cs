using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>Wrapped hints and the gesture/action columns in Help share text layout and clipping.</summary>
internal static class HelpTextPainter
{
    /// <summary>Touch descriptions use the same Help rows, with room to wrap the action beside the gesture.</summary>
    internal static void Gesture( SKCanvas canvas, SKRect bounds, WidgetVisual widget, ChromeContext context, SKPaint paint )
    {
        if ( widget.Label.Length == 0 )
        {
            Hint( canvas, bounds, widget.Detail!, context, paint );

            return;
        }

        var fraction = widget.Kind == WidgetKinds.HelpTyping ? TypingColumnFraction : TouchGestureColumnFraction;
        var split = bounds.Left + bounds.Width * fraction;
        var gesture = new SKRect( bounds.Left, bounds.Top, split, bounds.Bottom );
        var action = new SKRect( split, bounds.Top, bounds.Right, bounds.Bottom );
        context.Label( canvas, paint, widget.Label, gesture, context.Ink );
        Hint( canvas, action, widget.Detail!, context, paint );
    }

    private const float TypingColumnFraction = 0.65f;

    private const float TouchGestureColumnFraction = 0.35f;

    internal static void Hint( SKCanvas canvas, SKRect bounds, string label, ChromeContext context, SKPaint paint )
    {
        var style = context.Style( 11, 400 );
        var layout = context.TextEngine.Layout( label, style, MathF.Max( 1, bounds.Width - 2 * PanelGrid.TextInset ), context.Language );
        using var clip = new CanvasScope( canvas );
        canvas.ClipRect( bounds );
        paint.Style = SKPaintStyle.Fill;
        paint.Color = context.HelpInk( context.Palette.Muted );
        context.TextEngine.Draw( canvas, label, style, MathF.Max( 1, bounds.Width - 2 * PanelGrid.TextInset ),
            new( bounds.Left + PanelGrid.TextInset, bounds.MidY - layout.Size.Height / 2 ), paint, context.Language );
    }

}
