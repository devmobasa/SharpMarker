namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseToolbarNoticesText : ToolbarNoticesText
{
    public SimplifiedChineseToolbarNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _palette = transform( "调色板：{0}" );
        _itemHidden = transform( "已隐藏{0}" );
        _swatchIsNow = transform( "色块 {0} 现为 {1}" );
        SelectADrawingFirst = transform( "请先选择绘图" );
        StyleLibraryPersistenceIsNotAvailableYet = transform( "暂时无法保存样式库。" );
    }

    public override string SelectADrawingFirst { get; }

    public override string StyleLibraryPersistenceIsNotAvailableYet { get; }
}
