using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>The toolbar's groups, tooltips and layout menu.</summary>
public sealed partial class ToolbarText
{
    public required string Shapes { get; init; }

    public required string ShapesList { get; init; }

    public required string LockPosition { get; init; }

    public required string Restore { get; init; }

    public required string Move { get; init; }

    public required string UnpinToMoveTheToolbar { get; init; }

    public required string Layout { get; init; }

    public required string Pin { get; init; }

    public required string More { get; init; }

    public required string MoreStyles { get; init; }

    // Formats
    public required string RestoreToolbarFormat { get; init; }

    public required string ShapesFaceFormat { get; init; }

    public required string DragHideDisplayKeyboardFormat { get; init; }

    public string RestoreToolbar( string value ) =>
        string.Format( CultureInfo.InvariantCulture, RestoreToolbarFormat, value );

    public string ShapesFace( string shape ) =>
        string.Format( CultureInfo.InvariantCulture, ShapesFaceFormat, shape );

    public string DragHideDisplayKeyboard( string hide, string display, string keyboard ) =>
        string.Format( CultureInfo.InvariantCulture, DragHideDisplayKeyboardFormat, hide, display, keyboard );

    public static ToolbarText English { get; } = new( )
    {
        RestoreToolbarFormat = "Restore toolbar · {0}",
        DragHideDisplayKeyboardFormat = "Drag · {0} hide · {1} display · {2} keyboard",
        Shapes = "Shapes",
        ShapesList = "Shapes · rectangle, ellipse, polygons, redaction, sticky note, stamp",
        Restore = "Restore",
        Move = "Move",
        UnpinToMoveTheToolbar = "Unpin to move the toolbar",
        Layout = "Layout",
        Pin = "Pin",
        LockPosition = "Lock position",
        ShapesFaceFormat = "{0} · corner arrow for all shapes",
        More = "More",
        MoreStyles = "More styles…"
    };

    public static ToolbarText SimplifiedChinese { get; } = new( )
    {
        RestoreToolbarFormat = "恢复工具栏 · {0}",
        DragHideDisplayKeyboardFormat = "拖动 · {0} 隐藏 · {1} 显示 · {2} 键盘",
        Shapes = "形状",
        ShapesList = "形状 · 矩形、椭圆、多边形、遮盖、便签、印章",
        Restore = "恢复",
        Move = "移动",
        UnpinToMoveTheToolbar = "取消固定后可移动工具栏",
        Layout = "布局",
        Pin = "固定",
        LockPosition = "锁定位置",
        ShapesFaceFormat = "{0} · 点击角上的箭头查看全部形状",
        More = "更多",
        MoreStyles = "更多样式…"
    };
}
