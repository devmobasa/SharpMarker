using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>A panel's header: its title, and at its end a muted detail such as what the list is filtered by.</summary>
internal static class PanelHeaderPainter
{
    private const float Inset = 16;

    private const float Gap = 12;

    private const float TitleSize = 14;

    private const int TitleWeight = 600;

    private const float DetailSize = 12;

    private const int DetailWeight = 400;

    private const float CaretWidth = 1.5f;

    private const float CaretGap = 1;

    private const float CaretHeight = 14;

    /// <summary>The most of the header's room that the detail takes.</summary>
    private const float DetailShare = 0.5f;

    internal static void Paint( SKCanvas canvas, SKRect bounds, WidgetVisual widget, ChromeContext context, SKPaint paint )
    {
        var detail = widget.Detail ?? "";
        var typed = widget.Decoration as TypedDetail;
        var room = typed is null ? 0 : CaretGap + CaretWidth;
        var width = DetailWidth( bounds, detail, room, context );
        var title = new SKRect( bounds.Left + Inset, bounds.Top, bounds.Right - Inset - (width > 0 ? width + Gap : 0), bounds.Bottom );
        context.Text( canvas, paint, widget.Label, title, context.Ink, TitleSize, weight: TitleWeight );

        var box = new SKRect( bounds.Right - Inset - width, bounds.Top, bounds.Right - Inset, bounds.Bottom );
        if ( typed is not null )
        {
            Typed( canvas, box, typed.Field, context, paint );
        }
        else
        {
            context.Text( canvas, paint, detail, box, context.Palette.Muted, DetailSize, LabelAlign.End );
        }
    }

    /// <summary>What is typed, with its caret, its selection and the line under a composition; a long text moves so that the caret shows.</summary>
    private static void Typed( SKCanvas canvas, SKRect box, InlineTextFieldVisual field, ChromeContext context, SKPaint paint )
    {
        var style = new FieldTextStyle( context.Style( DetailSize, DetailWeight ), CaretWidth, CaretGap, CaretGap + CaretWidth, CaretHeight,
            context.HelpInk( context.Palette.Muted ) );

        using var scope = new CanvasScope( canvas );
        canvas.ClipRect( box );
        paint.Style = SKPaintStyle.Fill;
        FieldTextPainter.Paint( canvas, paint, box, field, style, context );
    }

    private static float DetailWidth( SKRect bounds, string detail, float caretRoom, ChromeContext context )
    {
        if ( detail.Length == 0 )
        {
            return 0;
        }

        return MathF.Min( context.Measure( detail, DetailSize, DetailWeight ) + caretRoom, (bounds.Width - 2 * Inset) * DetailShare );
    }
}
