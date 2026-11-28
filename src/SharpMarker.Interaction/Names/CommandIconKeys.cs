using SharpMarker.Config;

namespace SharpMarker.Interaction.Names;

/// <summary>
/// The icon keys of buttons and rows that run a command, which are the command ids. Interaction hands each button its key, and Rendering
/// paints by key without referencing Config, so these keys are named here.
/// </summary>
public static class CommandIconKeys
{
    public const string EditClearCanvas = CommandIds.EditClearCanvas;

    public const string EditDeleteSelected = CommandIds.EditDeleteSelected;

    public const string ImageCrop = CommandIds.ImageCrop;

    public const string ToolArrow = CommandIds.ToolArrow;

    public const string ToolCallout = CommandIds.ToolCallout;

    public const string ToolEllipse = CommandIds.ToolEllipse;

    public const string ToolEraser = CommandIds.ToolEraser;

    public const string ToolFreeformPolygon = CommandIds.ToolFreeformPolygon;

    public const string ToolHighlighter = CommandIds.ToolHighlighter;

    public const string ToolLine = CommandIds.ToolLine;

    public const string ToolParallelogram = CommandIds.ToolParallelogram;

    public const string ToolPen = CommandIds.ToolPen;

    public const string ToolPolygon = CommandIds.ToolPolygon;

    public const string ToolRectangle = CommandIds.ToolRectangle;

    public const string ToolRedaction = CommandIds.ToolRedaction;

    public const string ToolRhombus = CommandIds.ToolRhombus;

    public const string ToolSelect = CommandIds.ToolSelect;

    public const string ToolShapePen = CommandIds.ToolShapePen;

    public const string ToolStamp = CommandIds.ToolStamp;

    public const string ToolStickyNote = CommandIds.ToolStickyNote;

    public const string ToolText = CommandIds.ToolText;

    public const string ToolTriangle = CommandIds.ToolTriangle;
}
