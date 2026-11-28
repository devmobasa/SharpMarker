using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Chrome;

/// <summary>
/// What the overlay's toolbar adds to the shared item lists in <see cref="ToolbarCatalog"/>: the fly-out rule and each item's icon.
/// </summary>
internal static class ToolbarItems
{
    /// <summary>Every layout with a Polygon button shows it as the Shapes fly-out.</summary>
    internal static bool IsShapes( string name, ToolbarConfig toolbar ) => toolbar is { Enabled: true } && name == CommandNames.EnterPolygonMode;

    /// <summary>The item's name as the toolbar shows it.</summary>
    internal static string Label( CommandDef command, ToolbarConfig toolbar, UiText text ) =>
        IsShapes( command.Name, toolbar ) ? text.Popup.Shapes : command.Label;

    internal static string? Icon( string name ) => name switch
    {
        CommandNames.EnterObjectEraserMode => CommandIds.ToolEraser,
        CommandNames.EnterSelectMode => CommandIds.ToolSelect,
        CommandNames.EnterPenMode => CommandIds.ToolPen,
        CommandNames.ToggleShapePen => CommandIds.ToolShapePen,
        CommandNames.EnterHighlighterMode => CommandIds.ToolHighlighter,
        CommandNames.EnterLineMode => CommandIds.ToolLine,
        CommandNames.EnterArrowMode => CommandIds.ToolArrow,
        CommandNames.EnterRectangleMode => CommandIds.ToolRectangle,
        CommandNames.EnterEllipseMode => CommandIds.ToolEllipse,
        CommandNames.EnterPolygonMode => CommandIds.ToolPolygon,
        CommandNames.EnterTriangleMode => CommandIds.ToolTriangle,
        CommandNames.EnterParallelogramMode => CommandIds.ToolParallelogram,
        CommandNames.EnterRhombusMode => CommandIds.ToolRhombus,
        CommandNames.EnterFreeformPolygonMode => CommandIds.ToolFreeformPolygon,
        CommandNames.EnterRedactionMode => CommandIds.ToolRedaction,
        CommandNames.EnterTextMode => CommandIds.ToolText,
        CommandNames.EnterStickyNoteMode => CommandIds.ToolStickyNote,
        CommandNames.EnterStampMode => CommandIds.ToolStamp,
        CommandNames.EnterCalloutMode => CommandIds.ToolCallout,
        CommandNames.ToggleLaserPointer => ProtocolNames.ToolLaser,
        CommandNames.ToggleSpotlight => ProtocolNames.ToolSpotlight,
        CommandNames.ToggleHighlightPointer => ProtocolNames.ToolHighlightPointer,
        CommandNames.Undo => ProtocolNames.HistoryUndo,
        CommandNames.Redo => ProtocolNames.HistoryRedo,
        CommandNames.CaptureClipboardRegion => ProtocolNames.HistoryCapture,
        CommandNames.OpenCommandPalette => ProtocolNames.MenuSearch,
        CommandNames.CycleToolbarDisplay => ProtocolNames.ChromeMinimize,
        CommandNames.Exit => ProtocolNames.ChromeExit,
        CommandNames.ChooseStylePreset => ProtocolNames.PresetsMore,
        _ => null
    };
}
