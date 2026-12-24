namespace SharpMarker.Interaction.Localization;

/// <summary>The font picker's headings, search and loading states.</summary>
public sealed partial class FontPickerText
{
    public required string CloseTheFontPickerFirst { get; init; }

    public required string FontPicker { get; init; }

    public required string Monospace { get; init; }

    public required string AllFontsRecentFirst { get; init; }

    public required string SearchInstalledFamilies { get; init; }

    public required string LoadingInstalledFonts { get; init; }

    public required string Recent { get; init; }

    public required string NoMatches { get; init; }

    public required string Footer { get; init; }

    public static FontPickerText English { get; } = new( )
    {
        NoMatches = "No fonts match · Backspace to change the search",
        Footer = "↑↓ Choose · Tab Monospace · Enter Apply · Esc Cancel",
        CloseTheFontPickerFirst = "Close the font picker first",
        FontPicker = "Font picker",
        Monospace = "Monospace",
        AllFontsRecentFirst = "All fonts · recent first",
        SearchInstalledFamilies = "Search installed families…",
        LoadingInstalledFonts = "Loading installed fonts…",
        Recent = "Recent"
    };

    public static FontPickerText SimplifiedChinese { get; } = new( )
    {
        NoMatches = "无匹配字体 · Backspace 修改搜索",
        Footer = "↑↓ 选择 · Tab 等宽字体 · Enter 应用 · Esc 取消",
        CloseTheFontPickerFirst = "先关闭字体选择器",
        FontPicker = "字体选择器",
        Monospace = "等宽字体",
        AllFontsRecentFirst = "所有字体 · 最近优先",
        SearchInstalledFamilies = "搜索已安装字体族…",
        LoadingInstalledFonts = "正在加载已安装字体…",
        Recent = "最近"
    };
}
