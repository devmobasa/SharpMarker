using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

internal sealed partial class ChromePainter
{
    private void PresetSlot( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        ButtonPlate( canvas, bounds, widget );
        if ( widget.Color is null && widget.IconKey is null )
        {
            SlotNumber( canvas, widget.Label, bounds, Muted, LocalSlotStyle.PlaceholderSizePixels );

            return;
        }

        if ( widget.IconKey is { } icon )
        {
            _context.Icon( canvas, _paint, icon, bounds, WidgetInk( widget ) );
        }

        var number = new SKRect( bounds.Left + LocalSlotStyle.BadgeInsetPixels, bounds.Bottom - LocalSlotStyle.NumberHeightPixels,
            bounds.Left + LocalSlotStyle.NumberWidthPixels, bounds.Bottom - LocalSlotStyle.BadgeInsetPixels );

        SlotNumber( canvas, widget.Label, number, Ink, LocalSlotStyle.NumberSizePixels );

        var swatch = new SKRect( bounds.Right - LocalSlotStyle.BadgeInsetPixels - LocalSlotStyle.SwatchSizePixels,
            bounds.Top + LocalSlotStyle.BadgeInsetPixels, bounds.Right - LocalSlotStyle.BadgeInsetPixels,
            bounds.Top + LocalSlotStyle.BadgeInsetPixels + LocalSlotStyle.SwatchSizePixels );

        if ( widget.Color is not null )
        {
            Swatch( canvas, swatch, widget.Color, widget.Enabled );
        }
    }

    /// <summary>Numbers use their visible glyph bounds, so empty slots share the icons' centre line.</summary>
    private void SlotNumber( SKCanvas canvas, string number, SKRect bounds, SKColor color, float size )
    {
        var style = _context.Style( size, 400 );
        var ink = _context.TextEngine.InkBounds( number, style, null );
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = color;

        _context.TextEngine.Draw( canvas, number, style, null, new( bounds.MidX - ink.Center.X, bounds.MidY - ink.Center.Y ), _paint, _context.Language );
    }
}

file static class LocalSlotStyle
{
    internal const float BadgeInsetPixels = 3;

    internal const float NumberSizePixels = 10;

    internal const float PlaceholderSizePixels = 14;

    internal const float NumberWidthPixels = 11;

    internal const float NumberHeightPixels = 12;

    internal const float SwatchSizePixels = 6;
}
