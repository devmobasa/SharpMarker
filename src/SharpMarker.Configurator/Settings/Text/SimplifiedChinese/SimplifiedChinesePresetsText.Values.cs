using System.Collections.Frozen;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChinesePresetsText : PresetsText
{
    public override IReadOnlyDictionary<Tool, string> Tools { get; } = new Dictionary<Tool, string>
    {
        [Tool.Pen] = "画笔",
        [Tool.ShapePen] = "形状笔",
        [Tool.Line] = "直线",
        [Tool.Arrow] = "箭头",
        [Tool.Rectangle] = "矩形",
        [Tool.Ellipse] = "椭圆",
        [Tool.Polygon] = "多边形",
        [Tool.Highlighter] = "荧光笔",
        [Tool.Eraser] = "橡皮擦",
        [Tool.Select] = "选择",
        [Tool.Text] = "文本",
        [Tool.Laser] = "激光",
        [Tool.Callout] = "步骤标记",
        [Tool.Stamp] = "印章",
        [Tool.Spotlight] = "聚光灯",
        [Tool.ClickHighlights] = "点击高亮",
        [Tool.Image] = "图像",
        [Tool.Redaction] = "遮盖"
    }.ToFrozenDictionary( );

    public override string AlternativeKeys( IEnumerable<string> keys ) => string.Join( " 或 ", keys );
}
