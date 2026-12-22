using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;
using InteractionTokens = global::SharpMarker.Interaction.Names;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// The palette's search field: a filled, rounded plate with a magnifier at its start, or the open step's chip that the surface draws
/// over it, the query or its quieter placeholder with a caret, and a clear button at its end once something is typed. The field is
/// filled rather than ringed, so the chosen row below is the only thing drawn in the accent.
/// </summary>
internal static class SearchFieldPainter
{
    private const float Radius = 8;

    private const float IconSize = 16;

    private const float ClearSize = 12;

    private const float TextSize = 14;

    private const int TextWeight = 400;

    private const float CaretWidth = 1.5f;

    private const float CaretHeight = 16;

    /// <summary>The caret stands this far after the last letter, or this far before the placeholder's first.</summary>
    private const float CaretGap = 1;

    internal static void Field( SKCanvas canvas, SKRect plate, WidgetVisual widget, ChromeContext context, SKPaint paint )
    {
        ChromeContext.Plate( canvas, paint, plate, context.Palette.Raised, Radius );
        if ( widget.IconKey is { } icon )
        {
            var center = new SKPoint( plate.Left + PaletteSearchField.IconSlot / 2, plate.MidY );
            context.Icon( canvas, paint, icon, center, IconSize, context.Palette.Soft );
        }

        if ( widget.Clearable )
        {
            var center = new SKPoint( plate.Right - PaletteSearchField.ClearSlot / 2, plate.MidY );
            context.Icon( canvas, paint, InteractionTokens.ProtocolNames.ChromeExit, center, ClearSize, context.Palette.Soft );
        }
    }

    /// <summary>The query in the ink, or the placeholder in the muted ink, with the caret where the next letter goes.</summary>
    internal static void Query( SKCanvas canvas, SKRect box, InlineTextFieldVisual field, ChromeContext context, SKPaint paint )
    {
        var style = new FieldTextStyle( context.Style( TextSize, TextWeight ), CaretWidth, CaretGap, CaretGap + CaretWidth, CaretHeight );
        using var scope = new CanvasScope( canvas );
        canvas.ClipRect( box );
        paint.Style = SKPaintStyle.Fill;
        if ( field.Composed.Length > 0 )
        {
            FieldTextPainter.Paint( canvas, paint, box, field, style, context );

            return;
        }

        // The caret of an empty field stands at the start of its box, so the placeholder makes room for it.
        var room = field.Focused ? CaretWidth + CaretGap : 0;
        context.Text( canvas, paint, field.Placeholder, new( box.Left + room, box.Top, box.Right, box.Bottom ), context.Palette.Muted, TextSize,
            weight: TextWeight );
        if ( field.Focused )
        {
            paint.Color = context.Ink;
            canvas.DrawRect( FieldTextPainter.CaretBounds( box, box.Left, CaretHeight, style ), paint );
        }
    }
}
