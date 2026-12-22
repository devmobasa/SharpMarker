using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>An option in a panel: a mark that shows whether it is on, then its label.</summary>
internal static class ChoicePainter
{
    private const float PlateInset = 4;

    private const float MarkSize = 14;

    private const float MarkInset = 6;

    private const float BoxRadius = 3.5f;

    private const float DotRadius = 2.75f;

    private const float EdgeWidth = 1.5f;

    private const float TickWidth = 1.8f;

    private const byte DisabledEdgeAlpha = 120;

    private const float LabelGap = 6;

    private const float LabelEnd = 4;

    private const float LabelSize = 12;

    private const float IconCenter = 9;

    private const float IconSize = 16;

    private const float IconRoom = 24;

    /// <summary>Checkboxes share this path at their own origin, so repainting a checked option needs no temporary native wrappers.</summary>
    private static readonly SKPath Tick = BuildTick( );

    private static SKPath BuildTick( )
    {
        using var builder = new SKPathBuilder( );
        builder.MoveTo( 3.5f, 0.2f );
        builder.LineTo( 6, 2.8f );
        builder.LineTo( 10.5f, -2.8f );

        return builder.Detach( );
    }

    /// <summary>
    /// A plate only on hover or press; a 14 px box, or a ring for one of several, filled with the accent and ticked or dotted when on; then
    /// the label.
    /// </summary>
    internal static void Paint( SKCanvas canvas, SKRect bounds, WidgetVisual widget, ChromeContext context, SKPaint paint )
    {
        var plate = ChromeContext.Inset( bounds, 0, PlateInset );
        PaintPlate( canvas, plate, widget, context, paint );

        var box = MarkBox( plate, widget );
        var radius = widget.Look == WidgetLook.Radio ? MarkSize / 2 : BoxRadius;
        if ( widget is not { Checked: true, Enabled: true } )
        {
            PaintEmpty( canvas, box, radius, widget.Enabled, context, paint );
        }
        else if ( widget.Look == WidgetLook.Radio )
        {
            PaintDotted( canvas, box, context, paint );
        }
        else
        {
            PaintTicked( canvas, box, context, paint );
        }

        PaintLabel( canvas, plate, box, widget, context, paint );
    }

    private static void PaintPlate( SKCanvas canvas, SKRect plate, WidgetVisual widget, ChromeContext context, SKPaint paint )
    {
        if ( widget is { Enabled: true } and ({ Pressed: true } or { Hovered: true }) )
        {
            ChromeContext.Plate( canvas, paint, plate, widget.Pressed ? context.PressedPlate : context.Palette.RaisedHover );
        }

        if ( widget.Focused )
        {
            context.FocusRing( canvas, paint, plate );
        }
    }

    /// <summary>The mark stands before the label, or in the middle of a grid's cell, which has none.</summary>
    private static SKRect MarkBox( SKRect plate, WidgetVisual widget )
    {
        var left = widget.Label.Length == 0 ? plate.MidX - MarkSize / 2 : plate.Left + MarkInset;

        return SKRect.Create( left, plate.MidY - MarkSize / 2, MarkSize, MarkSize );
    }

    private static void PaintDotted( SKCanvas canvas, SKRect box, ChromeContext context, SKPaint paint )
    {
        ChromeContext.Plate( canvas, paint, box, context.Accent, MarkSize / 2 );
        paint.Color = context.AccentText;
        canvas.DrawCircle( box.MidX, box.MidY, DotRadius, paint );
    }

    private static void PaintTicked( SKCanvas canvas, SKRect box, ChromeContext context, SKPaint paint )
    {
        ChromeContext.Plate( canvas, paint, box, context.Accent, BoxRadius );
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = TickWidth;
        paint.StrokeCap = SKStrokeCap.Round;
        paint.StrokeJoin = SKStrokeJoin.Round;
        paint.Color = context.AccentText;
        using ( var saved = new CanvasScope( canvas ) )
        {
            canvas.Translate( box.Left, box.MidY );
            canvas.DrawPath( Tick, paint );
        }

        paint.StrokeCap = SKStrokeCap.Butt;
        paint.StrokeJoin = SKStrokeJoin.Miter;
        paint.Style = SKPaintStyle.Fill;
    }

    private static void PaintEmpty( SKCanvas canvas, SKRect box, float radius, bool enabled, ChromeContext context, SKPaint paint )
    {
        ChromeContext.Plate( canvas, paint, box, context.Palette.Raised, radius );
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = EdgeWidth;
        paint.Color = EdgeInk( enabled, context );
        var edge = ChromeContext.Inset( box, EdgeWidth / 2, EdgeWidth / 2 );
        canvas.DrawRoundRect( edge, radius - EdgeWidth / 2, radius - EdgeWidth / 2, paint );
        paint.Style = SKPaintStyle.Fill;
    }

    private static SKColor EdgeInk( bool enabled, ChromeContext context ) =>
        enabled ? context.Palette.CheckEdge : context.Palette.Muted.WithAlpha( DisabledEdgeAlpha );

    private static void PaintLabel( SKCanvas canvas, SKRect plate, SKRect box, WidgetVisual widget, ChromeContext context, SKPaint paint )
    {
        var ink = LabelInk( widget, context );
        var label = new SKRect( box.Right + LabelGap, plate.Top, plate.Right - LabelEnd, plate.Bottom );
        if ( widget.IconKey is { } icon && context.Icon( canvas, paint, icon, new( label.Left + IconCenter, plate.MidY ), IconSize, ink ) )
        {
            label.Left += IconRoom;
        }

        context.Text( canvas, paint, widget.Label, label, ink, LabelSize );
    }

    private static SKColor LabelInk( WidgetVisual widget, ChromeContext context )
    {
        if ( !widget.Enabled )
        {
            return context.Palette.Muted;
        }

        return widget.Hovered || widget.Checked == true ? context.Ink : context.Palette.InkSoft;
    }
}
