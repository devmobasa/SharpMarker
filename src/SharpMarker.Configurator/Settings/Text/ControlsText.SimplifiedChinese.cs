using System.Collections.Frozen;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

public sealed partial class ControlsText
{
    public static ControlsText SimplifiedChinese { get; } = new( )
    {
        QuickColors = new SimplifiedChineseColorCaptionsText( ),
        Cut = "剪切",
        Copy = "复制",
        Paste = "粘贴",
        Cancel = "取消",
        Reset = "重置",
        Modified = "已修改",
        Empty = "空",
        On = "开",
        Off = "关",
        None = "无",
        Choose = "选择…",
        Browse = "浏览…",
        NoFileDialog = "此桌面没有文件对话框。请直接输入路径。",
        DrawingColors = "绘图颜色",
        Hex = "十六进制",
        HexPlaceholder = "#rrggbb",
        ColorProblem = "使用 #rrggbb 或 #rrggbbaa。",
        EmptyColorHelp = "选择无可将设置留空。",
        Lightness = "亮度",
        Chroma = "色度",
        Hue = "色相",
        HueAndChroma = "色相和色度",
        FontUnavailable = "此设备上没有该字体；将使用回退字体。",
        FontCatalogUnavailable = "无法加载已安装的字体；输入的名称已保留。",
        MoveUp = "上移",
        MoveDown = "下移",
        Remove = "移除",
        ScrollLineUp = "向上滚动一行",
        ScrollLineDown = "向下滚动一行",
        ScrollPageUp = "向上滚动一页",
        ScrollPageDown = "向下滚动一页",
        ScrollPosition = "位置",
        CopySettingKey = "复制设置键名",
        ListSeparator = "、",
        ResetOneFormat = "重置 {0} 项设置？",
        ResetManyFormat = "重置 {0} 项设置？",
        ResetSettingFormat = "将 {0} 重置为默认值",
        DefaultValueFormat = "重置为默认值：{0}",
        BrowseForFormat = "浏览 {0}",
        ColorAsHexFormat = "{0} 的十六进制值",
        NoColorFormat = "无 {0}",
        MoveUpItemFormat = "上移 {0}",
        MoveDownItemFormat = "下移 {0}",
        RemoveItemFormat = "移除 {0}",
        NamedFormat = "{0}，{1}",
        ChosenFormat = "{0}，已选择",
        NumberWithUnitFormat = "{0} {1}",
        LightnessValueFormat = "{0}%",
        ChromaValueFormat = "{0:0.000}",
        HueValueFormat = "{0}°",
        DefaultCaptionFormat = "默认 {0}",
        ResetDefaultFormat = "重置为默认值（{0}）",
        LowercaseLabel = false,
        Colors = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            ["red"] = "红色",
            ["green"] = "绿色",
            ["blue"] = "蓝色",
            ["yellow"] = "黄色",
            ["orange"] = "橙色",
            ["pink"] = "粉色",
            ["purple"] = "紫色",
            ["cyan"] = "青色",
            ["white"] = "白色",
            ["black"] = "黑色"
        }.ToFrozenDictionary( StringComparer.Ordinal )
    };
}
