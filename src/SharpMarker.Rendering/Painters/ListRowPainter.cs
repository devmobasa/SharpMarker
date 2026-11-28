using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// A row of a key list, such as Help's: the label at the row's text inset, the menus' check when the row is the current one, then the
/// row's keys in keycaps as the palette and the canvas menu draw them. Only the row under the pointer or the keyboard has a plate, so the
/// current tool and the focused row never look alike. The plate and focus ring stop short of the panel's edge and of the scroll bar.
/// </summary>
internal static class ListRowPainter
{
    private const float CheckSize = 16;

    private const float PlateInset = 4;

    private const float PlateInsetY = 2;

    /// <summary>The scroll bar takes the last 5 px of the row, so the plate ends before it.</summary>
    private const float ScrollBarClearance = 8;

    /// <summary>The keys end this far inside the plate.</summary>
    private const float KeyInset = 4;

    /// <summary>The most of the row the keys may take, so a long list of keys never hides the label.</summary>
    private const float KeyShare = 0.45f;

    private const float LabelSize = 13;

    internal static void Paint( SKCanvas canvas, SKRect bounds, WidgetVisual widget, ChromeContext context, SKPaint paint )
    {
        var plate = new SKRect( bounds.Left + PlateInset, bounds.Top + PlateInsetY, bounds.Right - ScrollBarClearance, bounds.Bottom - PlateInsetY );
        Plate( canvas, plate, widget, context, paint );

        var right = plate.Right - KeyInset;
        if ( widget.Shortcut is { Length: > 0 } shortcut )
        {
            right = KeycapPainter.Draw( canvas, paint, context, shortcut, KeyRoom( bounds, plate, right, context ), widget.Enabled );
        }

        if ( widget.Checked == true )
        {
            var ink = widget.Enabled ? context.LinkInk : context.Palette.Muted;
            context.Icon( canvas, paint, ProtocolNames.MenuCheck, new( right - CheckSize / 2, bounds.MidY ), CheckSize, ink );
            right -= CheckSize;
        }

        context.Label( canvas, paint, widget.Label, new( bounds.Left, bounds.Top, right, bounds.Bottom ), Ink( widget, context ), LabelSize );
    }

    /// <summary>The plate of the row pressed, under the pointer or reached by the keyboard, which also has the focus ring.</summary>
    private static void Plate( SKCanvas canvas, SKRect plate, WidgetVisual widget, ChromeContext context, SKPaint paint )
    {
        if ( widget is { Pressed: true } or { Hovered: true } or { Focused: true } )
        {
            ChromeContext.Plate( canvas, paint, plate, widget.Pressed ? context.PressedPlate : context.Palette.Hover );
        }

        if ( widget.Focused )
        {
            context.FocusRing( canvas, paint, plate );
        }
    }

    /// <summary>Where the keys may go: right-aligned at <paramref name="right"/>, as tall as a keycap at the row's text size.</summary>
    private static SKRect KeyRoom( SKRect bounds, SKRect plate, float right, ChromeContext context )
    {
        var height = MathF.Min( context.HelpFontSize( KeycapPainter.Height ), plate.Height - 2 );

        return new( right - bounds.Width * KeyShare, bounds.MidY - height / 2, right, bounds.MidY + height / 2 );
    }

    private static SKColor Ink( WidgetVisual widget, ChromeContext context )
    {
        if ( !widget.Enabled )
        {
            return context.Palette.Muted;
        }

        return widget.Destructive ? context.Palette.Danger : context.Ink;
    }
}
