namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseRadialText : RadialText
{
    private static readonly Dictionary<RadialItem, string> LabelCaptions = new( )
    {
        [RadialItem.Pen] = "画笔",
        [RadialItem.Highlighter] = "荧光笔",
        [RadialItem.Shapes] = "形状",
        [RadialItem.Line] = "直线",
        [RadialItem.Rectangle] = "矩形",
        [RadialItem.Ellipse] = "椭圆",
        [RadialItem.Polygon] = "多边形",
        [RadialItem.ShapePen] = "形状笔",
        [RadialItem.Redaction] = "遮盖",
        [RadialItem.Arrow] = "箭头",
        [RadialItem.Select] = "选择",
        [RadialItem.Notes] = "便签",
        [RadialItem.Callout] = "步骤标记",
        [RadialItem.StickyNote] = "便签",
        [RadialItem.Text] = "文本",
        [RadialItem.Eraser] = "橡皮擦"
    };

    public SimplifiedChineseRadialText( Func<string, string>? transform = null ) : base( transform, LabelCaptions )
    {
    }
}
