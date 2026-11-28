namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseContextMenuText : ContextMenuText
{
    public SimplifiedChineseContextMenuText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Footer = transform( "↑↓ 选择 · Enter 执行 · Escape 关闭" );
        _selected = transform( "已选 {0} 项" );
        _selectionDetail = transform( "{0} · 已选 {1} 项" );
        CloseTheContextMenuFirst = transform( "先关闭右键菜单" );
        Back = transform( "返回" );
        Off = transform( "关" );
        PNG = transform( "PNG" );
    }

    public override string CloseTheContextMenuFirst { get; }

    public override string Back { get; }

    public override string Off { get; }

    public override string PNG { get; }
}
