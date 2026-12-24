using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>Notices from toolbar styles, palettes and presets.</summary>
public sealed partial class ToolbarNoticesText
{
    public required string SelectADrawingFirst { get; init; }

    public required string StyleLibraryPersistenceIsNotAvailableYet { get; init; }

    public required string PaletteFormat { get; init; }

    public required string ItemHiddenFormat { get; init; }

    public required string SwatchIsNowFormat { get; init; }

    public string Palette( string name ) =>
        string.Format( CultureInfo.InvariantCulture, PaletteFormat, name );

    public string ItemHidden( string name ) =>
        string.Format( CultureInfo.InvariantCulture, ItemHiddenFormat, name );

    public string SwatchIsNow( int number, string color ) =>
        string.Format( CultureInfo.InvariantCulture, SwatchIsNowFormat, number, color );

    public static ToolbarNoticesText English { get; } = new( )
    {
        PaletteFormat = "Palette: {0}",
        ItemHiddenFormat = "{0} hidden",
        SwatchIsNowFormat = "Swatch {0} is now {1}",
        SelectADrawingFirst = "Select a drawing first",
        StyleLibraryPersistenceIsNotAvailableYet = "Style library persistence is not available yet."
    };

    public static ToolbarNoticesText SimplifiedChinese { get; } = new( )
    {
        PaletteFormat = "调色板：{0}",
        ItemHiddenFormat = "已隐藏{0}",
        SwatchIsNowFormat = "色块 {0} 现为 {1}",
        SelectADrawingFirst = "请先选择绘图",
        StyleLibraryPersistenceIsNotAvailableYet = "暂时无法保存样式库。"
    };
}
