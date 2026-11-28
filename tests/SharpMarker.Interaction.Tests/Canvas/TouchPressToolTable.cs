using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

internal static class TouchPressToolTable
{
    public static TheoryData<Tool, bool> Cases => new( )
    {
        { Tool.Select, false },
        { Tool.Pen, true },
        { Tool.Highlighter, true },
        { Tool.Line, true },
        { Tool.Arrow, true },
        { Tool.Rectangle, true },
        { Tool.Ellipse, true },
        { Tool.Callout, false },
        { Tool.Text, false },
        { Tool.Eraser, true },
        { Tool.Laser, false },
        { Tool.Spotlight, false },
        { Tool.ClickHighlights, false },
        { Tool.Image, false },
        { Tool.Polygon, true },
        { Tool.ShapePen, true },
        { Tool.Redaction, true },
        { Tool.Stamp, true }
    };
}
