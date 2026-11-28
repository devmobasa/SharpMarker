using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Commands;

/// <summary>The settings a numbered slot writes, independent of selection and named-preset tracking.</summary>
internal static class PresetSlotSettings
{
    internal static bool Matches( PresetSlot? slot, ToolSettings tools, bool stickyNoteArmed, int sensitivity, (EraserMode Mode, EraserShape Shape) eraser,
        Rgba noteColor )
    {
        if ( slot is null || tools.CurrentTool != slot.Tool )
        {
            return false;
        }

        if ( slot.Tool == Tool.Text && stickyNoteArmed != slot.StickyNote )
        {
            return false;
        }

        if ( slot.RecognitionSensitivity is { } recognition && recognition != sensitivity )
        {
            return false;
        }

        if ( slot.Tool == Tool.Eraser && !IsSameEraser( slot, eraser ) )
        {
            return false;
        }

        if ( slot.NoteColor is { } color && color != noteColor )
        {
            return false;
        }

        // Applying preserves every unrelated setting. Record equality therefore checks only the fields the slot writes.
        return tools == ApplyTools( slot, tools );
    }

    /// <summary>An eraser slot's mode, and for the pixel eraser its brush, are the ones in use.</summary>
    private static bool IsSameEraser( PresetSlot slot, (EraserMode Mode, EraserShape Shape) eraser )
    {
        if ( slot.PixelEraser != (eraser.Mode == EraserMode.Pixel) )
        {
            return false;
        }

        return !slot.PixelEraser || slot.RectangleEraser == (eraser.Shape == EraserShape.Rectangle);
    }

    /// <summary>
    /// Every tool but the highlighter keeps its width inside the configured range, as the size commands do. The highlighter keeps its
    /// derived width, which the size commands do not clamp either.
    /// </summary>
    private static ToolSettings WithSlotStyle( ToolSettings tools, Tool target, Style style )
    {
        if ( target != Tool.Highlighter )
        {
            style = style with { Width = Math.Clamp( style.Width, tools.MinThickness, tools.MaxThickness ) };
        }

        return tools.WithStyles( tools.Styles.SetItem( target, style ) );
    }

    internal static ToolSettings ApplyTools( PresetSlot slot, ToolSettings tools )
    {
        var target = slot.Tool == Tool.ShapePen ? Tool.Pen : slot.Tool;
        tools = WithSlotStyle( tools, target, slot.Style );
        if ( slot.Tool is Tool.Text or Tool.Arrow )
        {
            tools = tools with { Text = slot.Text };
        }

        if ( slot.Tool is Tool.Pen or Tool.Highlighter or Tool.ShapePen )
        {
            tools = tools with { SmoothingPasses = slot.SmoothingPasses };
        }

        return tools with
        {
            StampGlyph = slot.Tool == Tool.Stamp ? slot.StampGlyph : tools.StampGlyph,
            StampSize = slot.Tool == Tool.Stamp ? slot.StampSize : tools.StampSize,
            Arrow = slot.Arrow ?? tools.Arrow,
            Polygon = slot.Polygon ?? tools.Polygon,
            Redaction = slot.Redaction ?? tools.Redaction
        };
    }
}
