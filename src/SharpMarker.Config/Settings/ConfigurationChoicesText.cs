using System.Collections.Frozen;

namespace SharpMarker.Config;

/// <summary>Selected captions for configuration enums shared by the overlay and Settings.</summary>
public abstract class ConfigurationChoicesText
{
    public abstract IReadOnlyDictionary<DragTool, string> DragTools { get; }

    public abstract IReadOnlyDictionary<ToolbarLayout, string> ToolbarLayouts { get; }
}

public sealed class EnglishConfigurationChoicesText : ConfigurationChoicesText
{
    public EnglishConfigurationChoicesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        DragTools = DragCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ) );
        ToolbarLayouts = LayoutCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ) );
    }

    public override IReadOnlyDictionary<DragTool, string> DragTools { get; }

    public override IReadOnlyDictionary<ToolbarLayout, string> ToolbarLayouts { get; }

    private static readonly IReadOnlyDictionary<DragTool, string> DragCaptions = new Dictionary<DragTool, string>
    {
        [DragTool.Default] = "Default",
        [DragTool.Select] = "Select",
        [DragTool.Pen] = "Pen",
        [DragTool.ShapePen] = "Shape Pen",
        [DragTool.Highlighter] = "Highlighter",
        [DragTool.Line] = "Line",
        [DragTool.Arrow] = "Arrow",
        [DragTool.Rectangle] = "Rectangle",
        [DragTool.Ellipse] = "Ellipse",
        [DragTool.Polygon] = "Polygon",
        [DragTool.Stamp] = "Stamp",
        [DragTool.Callout] = "Callout",
        [DragTool.Eraser] = "Eraser",
        [DragTool.Redaction] = "Redaction"
    };

    private static readonly IReadOnlyDictionary<ToolbarLayout, string> LayoutCaptions = new Dictionary<ToolbarLayout, string>
    {
        [ToolbarLayout.Simple] = "Simple",
        [ToolbarLayout.Regular] = "Regular",
        [ToolbarLayout.Advanced] = "Advanced"
    };
}
