using SkiaSharp;
using InteractionTokens = global::SharpMarker.Interaction.Names;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// Vector toolbar icons on a 24×24 grid: 2-unit strokes with round caps and joins, filled dots.
/// The geometry follows Wayscriber's MIT-licensed toolbar icon family, so the two tools read alike.
/// The caller owns the ink colour, hover and checked backgrounds, and the disabled colour.
/// </summary>
internal static partial class ToolbarIcons
{
    private delegate void Painter( IconGeometry canvas, SKPaint ink );

    private static readonly Dictionary<string, Painter> Painters = WithPanelIcons( new( StringComparer.Ordinal )
    {
        [InteractionTokens.ProtocolNames.ChromeDrag] = DrawDrag,
        [InteractionTokens.CommandIconKeys.ToolSelect] = DrawSelect,
        [InteractionTokens.CommandIconKeys.ToolPen] = DrawPen,
        [InteractionTokens.CommandIconKeys.ToolShapePen] = DrawShapePen,
        [InteractionTokens.CommandIconKeys.ToolHighlighter] = DrawMarker,
        [InteractionTokens.CommandIconKeys.ToolCallout] = DrawCallout,
        [InteractionTokens.CommandIconKeys.ToolStamp] = DrawStamp,
        [InteractionTokens.CommandIconKeys.ToolEraser] = DrawEraser,
        [InteractionTokens.ProtocolNames.ToolLaser] = DrawLaser,
        [InteractionTokens.ProtocolNames.ToolHighlightPointer] = DrawHighlightPointer,
        [InteractionTokens.CommandIconKeys.ToolLine] = DrawLine,
        [InteractionTokens.CommandIconKeys.ToolArrow] = DrawArrow,
        [LocalNames.ArrowStandard] = DrawArrow,
        [LocalNames.ArrowPointy] = DrawPointyArrow,
        [LocalNames.ArrowCurved] = DrawCurvedArrow,
        [InteractionTokens.CommandIconKeys.ToolRectangle] = DrawRectangle,
        [InteractionTokens.CommandIconKeys.ToolEllipse] = DrawEllipse,
        [InteractionTokens.CommandIconKeys.ToolPolygon] = DrawPolygon,
        [InteractionTokens.CommandIconKeys.ToolTriangle] = DrawTriangle,
        [InteractionTokens.CommandIconKeys.ToolParallelogram] = DrawParallelogram,
        [InteractionTokens.CommandIconKeys.ToolRhombus] = DrawRhombus,
        [InteractionTokens.CommandIconKeys.ToolFreeformPolygon] = DrawFreeformPolygon,
        [InteractionTokens.CommandIconKeys.ToolRedaction] = DrawRedaction,
        [InteractionTokens.ProtocolNames.ToolSpotlight] = DrawSpotlight,
        [InteractionTokens.CommandIconKeys.ToolText] = DrawText,
        [InteractionTokens.CommandIconKeys.ToolStickyNote] = DrawStickyNote,
        [InteractionTokens.ProtocolNames.ToolsShapes] = DrawShapes,
        [InteractionTokens.ProtocolNames.HistoryUndo] = DrawUndo,
        [InteractionTokens.ProtocolNames.HistoryRedo] = DrawRedo,
        [InteractionTokens.ProtocolNames.HistoryCapture] = DrawScreenshot,
        [InteractionTokens.ProtocolNames.HistoryMore] = DrawOverflow,
        [LocalNames.Recovery] = DrawRestore,
        [InteractionTokens.ProtocolNames.MenuReplay] = DrawRestore,
        [InteractionTokens.ProtocolNames.ChromeLayout] = DrawLayout,
        [InteractionTokens.ProtocolNames.ChromePin] = DrawPin,
        [InteractionTokens.ProtocolNames.ChromeMinimize] = DrawMinimize,
        [InteractionTokens.ProtocolNames.ChromeExit] = DrawClose,
        [LocalNames.StyleFill] = DrawFill,
        [InteractionTokens.ProtocolNames.PresetsMore] = DrawStyles,
        [LocalNames.Clear] = DrawClear,
        [InteractionTokens.CommandIconKeys.EditClearCanvas] = DrawClear,
        [InteractionTokens.CommandIconKeys.EditDeleteSelected] = DrawClear,
        [InteractionTokens.ProtocolNames.PickerCopy] = DrawCopy,
        [InteractionTokens.ProtocolNames.PickerPaste] = DrawPaste,
        [InteractionTokens.ProtocolNames.PickerEyedropper] = DrawEyedropper,
    } );
}

file static class LocalNames
{
    internal const string ArrowCurved = "arrow.curved";

    internal const string ArrowPointy = "arrow.pointy";

    internal const string ArrowStandard = "arrow.standard";

    internal const string Clear = "clear";

    internal const string Recovery = "recovery";

    internal const string StyleFill = "style.fill";
}
