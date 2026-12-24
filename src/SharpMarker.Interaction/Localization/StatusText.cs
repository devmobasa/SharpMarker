using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>The status bar's segments and tooltips.</summary>
public sealed partial class StatusText
{
    public required string StickyNote { get; init; }

    public required string ColorClickToPickAnother { get; init; }

    public required string ToolClickToChooseAnother { get; init; }

    public required string SpotlightMagnificationScrollOrToolbar { get; init; }

    public required string TextSizeClickToAdjust { get; init; }

    public required string StrengthClickToAdjust { get; init; }

    public required string SizeClickToAdjust { get; init; }

    public required string CurrentMonitorClickForNext { get; init; }

    public required string ClickHighlights { get; init; }

    public required string ClickHighlightsClickToTurnOff { get; init; }

    public required string ShowTheToolbarAgain { get; init; }

    public required string AboutSharpMarker { get; init; }

    public required string BoardClickToChangeIt { get; init; }

    public required string PagesClickToSwitchOrAddOne { get; init; }

    public required string Image { get; init; }

    public required string Moved { get; init; }

    public required string BoardMovedClickToPutBack { get; init; }

    public required string CustomColourProfileClickForNormalColours { get; init; }

    public required string PrintColours { get; init; }

    public required string PrintProfileSelectedClickForNormalColours { get; init; }

    public required string HighContrast { get; init; }

    public required string HighContrastSelectedClickForNormalColours { get; init; }

    public required string HelpTooltip { get; init; }

    public required string SearchEveryCommand { get; init; }

    public required string PageFormat { get; init; }

    public required string PixelsFormat { get; init; }

    public required string StrengthFormat { get; init; }

    public required string MagnificationFormat { get; init; }

    public required string FreezeMagnificationFormat { get; init; }

    public required string SelectionSizeFormat { get; init; }

    public required string SelectionItemsFormat { get; init; }

    public string PagePosition( int position, int count ) =>
        string.Format( CultureInfo.InvariantCulture, PageFormat, position, count );

    public string Pixels( float value ) =>
        string.Format( CultureInfo.InvariantCulture, PixelsFormat, value );

    public string Strength( float value ) =>
        string.Format( CultureInfo.InvariantCulture, StrengthFormat, value );

    public string Magnification( float value, bool freeze ) =>
        string.Format( CultureInfo.InvariantCulture, freeze ? FreezeMagnificationFormat : MagnificationFormat, value );

    public string Selection( int count, float width, float height )
    {
        var size = string.Format( CultureInfo.InvariantCulture, SelectionSizeFormat, width, height );

        return count == 1 ? size : string.Format( CultureInfo.InvariantCulture, SelectionItemsFormat, count, size );
    }

    public static StatusText English { get; } = new( )
    {
        HelpTooltip = "Every shortcut and command",
        SearchEveryCommand = "Search every command",
        PageFormat = "Page {0}/{1}",
        PixelsFormat = "{0:0} px",
        StrengthFormat = "Strength {0:0}",
        MagnificationFormat = "{0:0.##}×",
        FreezeMagnificationFormat = "{0:0.##}× (freeze to preview)",
        SelectionSizeFormat = "{0:0}×{1:0} px",
        SelectionItemsFormat = "{0} items: {1}",
        StickyNote = "Sticky note",
        ColorClickToPickAnother = "Colour: click to choose another",
        ToolClickToChooseAnother = "Tool: click to choose another",
        SpotlightMagnificationScrollOrToolbar = "Spotlight magnification: scroll on the canvas or adjust in the toolbar",
        TextSizeClickToAdjust = "Text size: click to adjust",
        StrengthClickToAdjust = "Strength: click to adjust",
        SizeClickToAdjust = "Size: click to adjust",
        CurrentMonitorClickForNext = "Current monitor: click to move to the next",
        ClickHighlights = "Click highlights",
        ClickHighlightsClickToTurnOff = "Click highlights: click to turn off",
        ShowTheToolbarAgain = "Show the toolbar again",
        AboutSharpMarker = "About Wayscriber",
        BoardClickToChangeIt = "Board: click to change it",
        PagesClickToSwitchOrAddOne = "Pages: click to switch or add one",
        Image = "Image",
        Moved = "Moved",
        BoardMovedClickToPutBack = "Board moved with Space+drag: click to put it back",
        CustomColourProfileClickForNormalColours = "Custom colour profile: click for normal colours",
        PrintColours = "Print colours",
        PrintProfileSelectedClickForNormalColours = "Print profile selected: click for normal colours",
        HighContrast = "High contrast",
        HighContrastSelectedClickForNormalColours = "High contrast selected: click for normal colours"
    };

    public static StatusText SimplifiedChinese { get; } = new( )
    {
        HelpTooltip = "所有快捷键和命令",
        SearchEveryCommand = "搜索所有命令",
        PageFormat = "页面 {0}/{1}",
        PixelsFormat = "{0:0} 像素",
        StrengthFormat = "强度 {0:0}",
        MagnificationFormat = "{0:0.##}×",
        FreezeMagnificationFormat = "{0:0.##}×（冻结以预览）",
        SelectionSizeFormat = "{0:0} × {1:0} 像素",
        SelectionItemsFormat = "{0} 项：{1}",
        StickyNote = "便签",
        ColorClickToPickAnother = "颜色：点击换色",
        ToolClickToChooseAnother = "工具：点击更换工具",
        SpotlightMagnificationScrollOrToolbar = "聚光灯放大倍数：在画布滚动或在工具栏调整",
        TextSizeClickToAdjust = "字号：点击调整",
        StrengthClickToAdjust = "强度：点击调整",
        SizeClickToAdjust = "大小：点击调整",
        CurrentMonitorClickForNext = "当前显示器：点击移至下一个",
        ClickHighlights = "点击高亮",
        ClickHighlightsClickToTurnOff = "点击高亮：点击关闭",
        ShowTheToolbarAgain = "重新显示工具栏",
        AboutSharpMarker = "关于 Wayscriber",
        BoardClickToChangeIt = "画板：点击更换",
        PagesClickToSwitchOrAddOne = "页面：点击切换或添加",
        Image = "图像",
        Moved = "已移动",
        BoardMovedClickToPutBack = "画板已通过 Space+drag 移动：点击复位",
        CustomColourProfileClickForNormalColours = "自定义颜色配置：点击恢复正常颜色",
        PrintColours = "打印颜色",
        PrintProfileSelectedClickForNormalColours = "已选打印配置：点击恢复正常颜色",
        HighContrast = "高对比度",
        HighContrastSelectedClickForNormalColours = "已选高对比度：点击恢复正常颜色"
    };
}
