namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseToolbarText : ToolbarText
{
    public SimplifiedChineseToolbarText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _restoreToolbar = transform( "恢复工具栏 · {0}" );
        _dragHideDisplayKeyboard = transform( "拖动 · {0} 隐藏 · {1} 显示 · {2} 键盘" );
        Shapes = transform( "形状" );
        ShapesList = transform( "形状 · 矩形、椭圆、多边形、遮盖、便签、印章" );
        Restore = transform( "恢复" );
        Move = transform( "移动" );
        UnpinToMoveTheToolbar = transform( "取消固定后可移动工具栏" );
        Layout = transform( "布局" );
        Pin = transform( "固定" );
        LockPosition = transform( "锁定位置" );
        _shapesFace = transform( "{0} · 点击角上的箭头查看全部形状" );
        More = transform( "更多" );
        MoreStyles = transform( "更多样式…" );
    }

    public override string Shapes { get; }

    public override string ShapesList { get; }

    public override string Restore { get; }

    public override string Move { get; }

    public override string UnpinToMoveTheToolbar { get; }

    public override string Layout { get; }

    public override string Pin { get; }

    public override string LockPosition { get; }

    public override string More { get; }

    public override string MoreStyles { get; }
}
