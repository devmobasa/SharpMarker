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
    internal static void Query( SKCanvas canvas, SKRect box, WidgetVisual widget, ChromeContext context, SKPaint paint )
    {
        var ink = widget.Placeholder ? context.Palette.Muted : context.Ink;
        context.Text( canvas, paint, widget.Label, TextBox( box, widget ), ink, TextSize, weight: TextWeight );
        if ( !widget.Focused )
        {
            return;
        }

        // The query's box clips what is drawn, so the caret of an empty field stands at its start and the placeholder makes room for it.
        var x = widget.Placeholder ? box.Left : CaretAfterText( box, widget.Label, context );
        paint.Style = SKPaintStyle.Fill;
        paint.Color = context.Ink;

        // Whole pixels keep the thin caret crisp instead of smearing it into grey.
        canvas.DrawRect( MathF.Round( x ), MathF.Round( box.MidY - CaretHeight / 2 ), CaretWidth, CaretHeight, paint );
    }

    private static SKRect TextBox( SKRect box, WidgetVisual widget ) =>
        widget is { Placeholder: true, Focused: true } ? new( box.Left + CaretWidth + CaretGap, box.Top, box.Right, box.Bottom ) : box;

    private static float CaretAfterText( SKRect box, string text, ChromeContext context ) =>
        MathF.Min( box.Left + context.Measure( text, TextSize, TextWeight ) + CaretGap, box.Right - CaretWidth );
}
