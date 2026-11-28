namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseFontPickerText : FontPickerText
{
    public SimplifiedChineseFontPickerText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        NoMatches = transform( "无匹配字体 · Backspace 修改搜索" );
        Footer = transform( "↑↓ 选择 · Tab 等宽字体 · Enter 应用 · Esc 取消" );
        CloseTheFontPickerFirst = transform( "先关闭字体选择器" );
        FontPicker = transform( "字体选择器" );
        Monospace = transform( "等宽字体" );
        AllFontsRecentFirst = transform( "所有字体 · 最近优先" );
        SearchInstalledFamilies = transform( "搜索已安装字体族…" );
        LoadingInstalledFonts = transform( "正在加载已安装字体…" );
        Recent = transform( "最近" );
    }

    public override string CloseTheFontPickerFirst { get; }

    public override string FontPicker { get; }

    public override string Monospace { get; }

    public override string AllFontsRecentFirst { get; }

    public override string SearchInstalledFamilies { get; }

    public override string LoadingInstalledFonts { get; }

    public override string Recent { get; }
}
