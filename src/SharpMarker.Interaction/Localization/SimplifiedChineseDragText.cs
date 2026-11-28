using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseDragText : DragText
{
    private readonly string _left;

    private readonly string _selected;

    private readonly string _right;

    private readonly string _middle;

    private readonly string _color;

    public SimplifiedChineseDragText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Shortcuts = new SimplifiedChineseDragShortcutText( );
        Tools = new Dictionary<DragTool, string>
        {
            [DragTool.Default] = transform( "默认" ),
            [DragTool.Select] = transform( "选择" ),
            [DragTool.Pen] = transform( "画笔" ),
            [DragTool.ShapePen] = transform( "形状笔" ),
            [DragTool.Highlighter] = transform( "荧光笔" ),
            [DragTool.Line] = transform( "直线" ),
            [DragTool.Arrow] = transform( "箭头" ),
            [DragTool.Rectangle] = transform( "矩形" ),
            [DragTool.Ellipse] = transform( "椭圆" ),
            [DragTool.Polygon] = transform( "多边形" ),
            [DragTool.Callout] = transform( "步骤标记" ),
            [DragTool.Stamp] = transform( "印章" ),
            [DragTool.Eraser] = transform( "橡皮擦" ),
            [DragTool.Redaction] = transform( "遮盖" )
        }.ToFrozenDictionary( );
        _left = transform( "左键：{0}" );
        _selected = transform( "左键：{0} / 所选工具" );
        _right = transform( "{0} · 右键：{1}" );
        _middle = transform( "{0} · 中键：{1}" );
        _color = transform( "{0}（{1}）" );
        ShapeStyleLabel = transform( "绘制形状时" );
        ShapeStyleHelp = transform( "启用时Ctrl/Shift+颜色键、+/-替代默认；自定键优先" );
    }

    public override string ShapeStyleLabel { get; }

    public override string ShapeStyleHelp { get; }

    public override DragShortcutText Shortcuts { get; }

    public override IReadOnlyDictionary<DragTool, string> Tools { get; }

    public override string Left( DragBinding binding, bool selected ) =>
        string.Format( CultureInfo.InvariantCulture, selected ? _selected : _left, BindingLabel( binding ) );

    public override string Right( string label, DragBinding binding ) => AddButton( _right, label, binding );

    public override string Middle( string label, DragBinding binding ) => AddButton( _middle, label, binding );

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

        return binding.Color is { } color ? string.Format( CultureInfo.InvariantCulture, _color, tool, color ) : tool;
    }
}
