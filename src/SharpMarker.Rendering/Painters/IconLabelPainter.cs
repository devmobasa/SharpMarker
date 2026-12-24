using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// A toolbar button that names itself: an icon, then its label. Its plate shows only on hover or press and has the inset of the icon
/// buttons' plates, so the button lines up with them.
/// </summary>
internal static class IconLabelPainter
{
    private const float PlateInset = 3;

    private const float PlateRadius = 5;

    private const float IconCenter = 20;

    private const float IconSize = 16;

    private const float LabelInset = 34;

    private const float LabelEndInset = 6;

    private const float LabelSize = 12;

    internal static void Paint( SKCanvas canvas, SKRect bounds, WidgetVisual widget, ChromeContext context, SKPaint paint )
    {
        var plate = ChromeContext.Inset( bounds, PlateInset, PlateInset );
        if ( widget is { Hovered: true } or { Pressed: true } )
        {
            ChromeContext.Plate( canvas, paint, plate, widget.Pressed ? context.PressedPlate : context.Palette.Hover, PlateRadius );
        }

        if ( widget.Focused )
        {
            context.FocusRing( canvas, paint, plate );
        }

        var ink = widget.Enabled ? context.Ink : context.Palette.Muted;
        if ( widget.IconKey is { } icon )
        {
            context.Icon( canvas, paint, icon, new( bounds.Left + IconCenter, bounds.MidY ), IconSize, ink );
        }

        var label = new SKRect( bounds.Left + LabelInset, bounds.Top, bounds.Right - LabelEndInset, bounds.Bottom );
        context.Text( canvas, paint, widget.Label, label, ink, LabelSize );
    }
}
