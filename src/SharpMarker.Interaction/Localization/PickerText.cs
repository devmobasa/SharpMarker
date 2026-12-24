using System.Globalization;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Localization;

/// <summary>The colour picker's title, actions and labels.</summary>
public sealed partial class PickerText
{
    public required string CloseTheColorPickerFirst { get; init; }

    public required string PenColor { get; init; }

    public required string TextColor { get; init; }

    public required string NoteColor { get; init; }

    public required string BoardColor { get; init; }

    public required string FillColorOneFormat { get; init; }

    public required string FillColorManyFormat { get; init; }

    public required string OutlineColorOneFormat { get; init; }

    public required string OutlineColorManyFormat { get; init; }

    public required string QuickColorFormat { get; init; }

    public required string Copy { get; init; }

    public required string Paste { get; init; }

    public required string Pick { get; init; }

    public required string Revert { get; init; }

    /// <summary>Loads the colour Wayscriber ships for a quick-colour slot, as Wayscriber 0.9's recolour picker does.</summary>
    public required string Default { get; init; }

    public required string Done { get; init; }

    public required string NoRecentColors { get; init; }

    public required string Lightness { get; init; }

    public required string Chroma { get; init; }

    public required string Hue { get; init; }

    public required string Alpha { get; init; }

    public required string MakeReadable { get; init; }

    public required string PercentFormat { get; init; }

    public required string ChromaFormat { get; init; }

    public required string DegreesFormat { get; init; }

    public required string HardToSeeOnFormat { get; init; }

    public string FillColor( int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? FillColorOneFormat : FillColorManyFormat, count );

    public string OutlineColor( int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? OutlineColorOneFormat : OutlineColorManyFormat, count );

    public string QuickColor( int slot, string key ) =>
        string.Format( CultureInfo.InvariantCulture, QuickColorFormat, slot, key );

    /// <summary>Lightness from 0 to 1 as a whole percentage, such as "62%".</summary>
    public string LightnessValue( double lightness ) =>
        string.Format( CultureInfo.InvariantCulture, PercentFormat, OklchReadouts.Percent( lightness ) );

    /// <summary>OKLCH chroma to three decimals, such as "0.193".</summary>
    public string ChromaValue( double chroma ) =>
        string.Format( CultureInfo.InvariantCulture, ChromaFormat, chroma );

    /// <summary>A hue in whole degrees, such as "258°".</summary>
    public string HueValue( double hue ) =>
        string.Format( CultureInfo.InvariantCulture, DegreesFormat, OklchReadouts.Degrees( hue ) );

    /// <summary>A colour's alpha from 0 to 1 as a whole percentage, such as "100%".</summary>
    public string AlphaValue( double alpha ) =>
        string.Format( CultureInfo.InvariantCulture, PercentFormat, OklchReadouts.Percent( alpha ) );

    /// <summary>Under the preview, when the colour is hard to see on the page's board, naming the board.</summary>
    public string HardToSeeOn( string board ) =>
        string.Format( CultureInfo.InvariantCulture, HardToSeeOnFormat, board );

    public static PickerText English { get; } = new( )
    {
        CloseTheColorPickerFirst = "Close the colour picker first",
        PenColor = "Pen colour",
        TextColor = "Text colour",
        NoteColor = "Note colour",
        BoardColor = "Board colour",
        FillColorManyFormat = "Fill · {0} shapes",
        FillColorOneFormat = "Fill · 1 shape",
        OutlineColorManyFormat = "Outline · {0} shapes",
        OutlineColorOneFormat = "Outline · 1 shape",
        QuickColorFormat = "Quick colour {0} · {1}",
        Copy = "Copy",
        Paste = "Paste",
        Pick = "Pick",
        Revert = "Revert",
        Default = "Default",
        Done = "Done",
        NoRecentColors = "No recent colours",
        Lightness = "Lightness",
        Chroma = "Chroma",
        Hue = "Hue",
        Alpha = "Opacity",
        MakeReadable = "Make readable",
        PercentFormat = "{0}%",
        ChromaFormat = "{0:0.000}",
        DegreesFormat = "{0}°",
        HardToSeeOnFormat = "Hard to see on {0}"
    };

    public static PickerText SimplifiedChinese { get; } = new( )
    {
        CloseTheColorPickerFirst = "先关闭颜色选择器",
        PenColor = "画笔颜色",
        TextColor = "文本颜色",
        NoteColor = "便签颜色",
        BoardColor = "画板颜色",
        FillColorManyFormat = "填充 · {0} 个形状",
        FillColorOneFormat = "填充 · {0} 个形状",
        OutlineColorManyFormat = "轮廓 · {0} 个形状",
        OutlineColorOneFormat = "轮廓 · {0} 个形状",
        QuickColorFormat = "快捷颜色 {0} · {1}",
        Copy = "复制",
        Paste = "粘贴",
        Pick = "取色",
        Revert = "还原",
        Default = "默认",
        Done = "完成",
        NoRecentColors = "暂无最近颜色",
        Lightness = "亮度",
        Chroma = "色度",
        Hue = "色相",
        Alpha = "不透明度",
        MakeReadable = "提高对比度",
        PercentFormat = "{0}%",
        ChromaFormat = "{0:0.000}",
        DegreesFormat = "{0}°",
        HardToSeeOnFormat = "在“{0}”上难以看清"
    };
}
