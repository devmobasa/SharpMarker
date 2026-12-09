using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Services.Previews;

public sealed class SimplifiedChineseStylePreviewText : StylePreviewText
{
    public override string Title => "预览";

    public override string Help => "按绘图层的绘制方式预览尚未保存的修改。";

    public override string Both => "全部";

    public override string Whiteboard => "白板";

    public override string Blackboard => "黑板";

    public override string Highlighter => "荧光笔";

    public override string Label => "标签";

    public override string Letters => "Aa 中文";

    public override string Empty => "空";

    public override string Keywords => "预览 示例 样式 绘图 画笔";

    public override string Failure( string reason ) => $"无法绘制预览：{reason}";

    public override string NoPreview( Tool tool ) => $"此工具无预览：{PlaceholderTool( tool )}";

    private static string PlaceholderTool( Tool tool ) => tool switch
    {
        Tool.Pen => "画笔",
        Tool.ShapePen => "形状笔",
        Tool.Line => "直线",
        Tool.Arrow => "箭头",
        Tool.Rectangle => "矩形",
        Tool.Ellipse => "椭圆",
        Tool.Polygon => "多边形",
        Tool.Highlighter => "荧光笔",
        Tool.Select => "选择",
        Tool.Eraser => "橡皮擦",
        Tool.Laser => "激光",
        Tool.Spotlight => "聚光灯",
        Tool.ClickHighlights => "点击高亮",
        Tool.Image => "图像",
        Tool.Text => "文本",
        Tool.Callout => "步骤标记",
        Tool.Stamp => "印章",
        Tool.Redaction => "遮盖",
        _ => ToolCaptions.Name( tool )
    };

    public override string Describe( string board, string color, float width, StrokeHalo halo ) => string.Format( CultureInfo.InvariantCulture,
        "{0}预览：{1}画笔 {2} 像素，光晕 {3}；画笔、荧光笔、箭头和文字。", board, color, width, Halo( halo ) );

    private static string Halo( StrokeHalo halo ) => halo switch
    {
        StrokeHalo.Off => "关闭",
        StrokeHalo.On => "开启",
        _ => "自动"
    };
}
