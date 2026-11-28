using System.Collections.Frozen;

namespace SharpMarker.Config;

/// <summary>Simplified Chinese captions for configuration enums shared by the overlay and Settings.</summary>
public sealed class SimplifiedChineseConfigurationChoicesText : ConfigurationChoicesText
{
    public SimplifiedChineseConfigurationChoicesText( )
    {
        DragTools = DragCaptions.ToFrozenDictionary( );
        ToolbarLayouts = LayoutCaptions.ToFrozenDictionary( );
    }

    public override IReadOnlyDictionary<DragTool, string> DragTools { get; }

    public override IReadOnlyDictionary<ToolbarLayout, string> ToolbarLayouts { get; }

    private static readonly IReadOnlyDictionary<DragTool, string> DragCaptions = new Dictionary<DragTool, string>
    {
        [DragTool.Default] = "默认",
        [DragTool.Select] = "选择",
        [DragTool.Pen] = "画笔",
        [DragTool.ShapePen] = "形状笔",
        [DragTool.Highlighter] = "荧光笔",
        [DragTool.Line] = "直线",
        [DragTool.Arrow] = "箭头",
        [DragTool.Rectangle] = "矩形",
        [DragTool.Ellipse] = "椭圆",
        [DragTool.Polygon] = "多边形",
        [DragTool.Stamp] = "印章",
        [DragTool.Callout] = "步骤标记",
        [DragTool.Eraser] = "橡皮擦",
        [DragTool.Redaction] = "遮盖"
    };

    private static readonly IReadOnlyDictionary<ToolbarLayout, string> LayoutCaptions = new Dictionary<ToolbarLayout, string>
    {
        [ToolbarLayout.Simple] = "简单",
        [ToolbarLayout.Regular] = "常规",
        [ToolbarLayout.Advanced] = "高级"
    };
}
