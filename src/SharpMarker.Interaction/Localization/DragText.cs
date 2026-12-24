using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Interaction.Localization;

public sealed partial class DragText
{
    public required string ShapeStyleLabel { get; init; }

    public required string ShapeStyleHelp { get; init; }

    public required DragShortcutText Shortcuts { get; init; }

    public required IReadOnlyDictionary<DragTool, string> Tools { get; init; }

    public required string LeftFormat { get; init; }

    public required string SelectedFormat { get; init; }

    public required string RightFormat { get; init; }

    public required string MiddleFormat { get; init; }

    public required string ColorFormat { get; init; }

    public string Left( DragBinding binding, bool selected ) =>
        string.Format( CultureInfo.InvariantCulture, selected ? SelectedFormat : LeftFormat, BindingLabel( binding ) );

    public string Right( string label, DragBinding binding ) => AddButton( RightFormat, label, binding );

    public string Middle( string label, DragBinding binding ) => AddButton( MiddleFormat, label, binding );

    private string AddButton( string format, string label, DragBinding binding )
    {
        if ( binding.Tool == DragTool.Default )
        {
            return label;
        }

        return string.Format( CultureInfo.InvariantCulture, format, label, BindingLabel( binding ) );
    }

    private string BindingLabel( DragBinding binding )
    {
        var tool = Tools[binding.Tool];

        return binding.Color is { } color ? string.Format( CultureInfo.InvariantCulture, ColorFormat, tool, color ) : tool;
    }

    public static DragText English { get; } = new( )
    {
        Shortcuts = new EnglishDragShortcutText( ),
        Tools = new EnglishConfigurationChoicesText( ).DragTools,
        LeftFormat = "Left: {0}",
        SelectedFormat = "Left: {0} / selected tool",
        RightFormat = "{0} · Right: {1}",
        MiddleFormat = "{0} · Middle: {1}",
        ColorFormat = "{0} ({1})",
        ShapeStyleLabel = "Shape drag",
        ShapeStyleHelp = "Ctrl/Shift colours, +/- replace defaults when on; your chords keep their commands."
    };

    public static DragText SimplifiedChinese { get; } = new( )
    {
        Shortcuts = new SimplifiedChineseDragShortcutText( ),
        Tools = new Dictionary<DragTool, string>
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
            [DragTool.Callout] = "步骤标记",
            [DragTool.Stamp] = "印章",
            [DragTool.Eraser] = "橡皮擦",
            [DragTool.Redaction] = "遮盖"
        }.ToFrozenDictionary( ),
        LeftFormat = "左键：{0}",
        SelectedFormat = "左键：{0} / 所选工具",
        RightFormat = "{0} · 右键：{1}",
        MiddleFormat = "{0} · 中键：{1}",
        ColorFormat = "{0}（{1}）",
        ShapeStyleLabel = "绘制形状时",
        ShapeStyleHelp = "启用时Ctrl/Shift+颜色键、+/-替代默认；自定键优先"
    };
}
