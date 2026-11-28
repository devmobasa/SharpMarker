using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// What asks for attention: a small orange dot in a panel-coloured ring that marks something needing it, such as a colour hard to see on
/// the board; and the parts of a notice card that read in order: a problem's orange bar, a semibold heading over smaller, quieter
/// details, and its main action standing on the accent ahead of the rest.
/// </summary>
internal static class NoticePainter
{
    internal static readonly SKColor WarningInk = new( 255, 128, 32 );

    private const float WarningDotRadius = 4;

    /// <summary>How far a warning dot reaches from its centre, its dark edge included; a dot stays this far inside its control.</summary>
    private const float WarningReach = WarningDotRadius + WarningEdgeWidth;

    private const float WarningEdgeWidth = 2;

    /// <summary>The space a warning dot takes before a hint's text, the dot included.</summary>
    private const float WarningMarkWidth = 12;

    /// <summary>A notice button's plate sits this far inside its node, as every action button's does.</summary>
    private const float PlateInset = 3;

    private const float PlateRadius = 5;

    private const float LabelSize = 13;

    private const int ActionWeight = 600;

    private const int HeadingWeight = 600;

    private const float DetailSize = 12;

    private const float LinePadding = 8;

    private const float FocusWidth = 2;

    /// <summary>Paints a notice's own parts.</summary>
    /// <returns>Whether the widget was one of them.</returns>
    internal static bool TryPaint( SKCanvas canvas, SKPaint paint, ChromeContext context, SKRect bounds, WidgetVisual widget )
    {
        switch ( widget )
        {
            case { Kind: WidgetKinds.ActionButton, Primary: true, Enabled: true }:
                PrimaryAction( canvas, paint, context, bounds, widget );

                return true;
            case { Kind: WidgetKinds.NoticeHeading }:
                context.Text( canvas, paint, widget.Label, LineBox( bounds ), context.Ink, LabelSize, LabelAlign.Start, HeadingWeight );

                return true;
            case { Kind: WidgetKinds.NoticeDetail }:
                context.Text( canvas, paint, widget.Label, LineBox( bounds ), context.Palette.Soft, DetailSize );

                return true;
            case { Kind: WidgetKinds.NoticeMark }:
                ChromeContext.Plate( canvas, paint, bounds, WarningInk, bounds.Width / 2 );

                return true;
            default:
                return false;
        }
    }

    /// <summary>A line of a notice's message keeps the padding of every left-aligned label clear at each end.</summary>
    private static SKRect LineBox( SKRect bounds ) => ChromeContext.Inset( bounds, LinePadding, 0 );

    /// <summary>
    /// The accent plate with its contrasting semibold label, as the tour's Next; pressed, it sinks to the pressed plate. Focused, a ring
    /// stands a pixel clear of the plate, where it is on the other buttons, so it shows against the accent too.
    /// </summary>
    private static void PrimaryAction( SKCanvas canvas, SKPaint paint, ChromeContext context, SKRect bounds, WidgetVisual widget )
    {
        var plate = ChromeContext.Inset( bounds, PlateInset, PlateInset );
        ChromeContext.Plate( canvas, paint, plate, widget.Pressed ? context.PressedPlate : context.Accent, PlateRadius );
        if ( widget.Focused )
        {
            FocusRing( canvas, paint, context.Accent, ChromeContext.Inset( plate, -FocusWidth, -FocusWidth ) );
        }

        var ink = widget.Pressed ? context.Ink : context.AccentText;
        context.Text( canvas, paint, widget.Label, plate, ink, LabelSize, LabelAlign.Center, ActionWeight );
    }

    private static void FocusRing( SKCanvas canvas, SKPaint paint, SKColor color, SKRect ring )
    {
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = FocusWidth;
        paint.Color = color;
        canvas.DrawRoundRect( ring, PlateRadius + FocusWidth, PlateRadius + FocusWidth, paint );
        paint.Style = SKPaintStyle.Fill;
    }

    /// <summary>Puts a warning dot where a label's text would start and answers the bounds left for the text.</summary>
    internal static SKRect WarningMark( SKCanvas canvas, SKPaint paint, SKColor panel, SKRect bounds )
    {
        WarningDot( canvas, paint, panel, new( bounds.Left + WarningMarkWidth, bounds.MidY ) );

        return bounds with { Left = bounds.Left + WarningMarkWidth };
    }

    /// <summary>Puts a warning dot on a chip's top-right corner, kept inside the control that holds the chip.</summary>
    internal static void CornerWarning( SKCanvas canvas, SKPaint paint, SKColor panel, SKRect chip, SKRect control )
    {
        var center = new SKPoint( MathF.Min( chip.Right, control.Right - WarningReach ), MathF.Max( chip.Top, control.Top + WarningReach ) );
        WarningDot( canvas, paint, panel, center );
    }

    private static void WarningDot( SKCanvas canvas, SKPaint paint, SKColor panel, SKPoint center )
    {
        paint.Style = SKPaintStyle.Fill;
        paint.Color = panel;
        canvas.DrawCircle( center, WarningReach, paint );
        paint.Color = WarningInk;
        canvas.DrawCircle( center, WarningDotRadius, paint );
    }
}
