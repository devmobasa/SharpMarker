using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>The status bar's Simplified Chinese item labels and complete descriptions.</summary>
public sealed partial class SimplifiedChineseSettingsText : SettingsText
{
    private static readonly IReadOnlyDictionary<string, SettingText> StatusSettings = new Dictionary<string, SettingText>( StringComparer.Ordinal )
    {
        ["showStatusSelectionInfo"] = new( "所选对象的尺寸；选中多个时显示数量。", Label: "选区信息" ),
        ["showStatusBoard"] = new( "画板名称。", Label: "画板" ),
        ["showStatusPage"] = new( "页面在画板中的位置及其名称。", Label: "页面" ),
        ["showStatusColor"] = new( "色点，或普通圆点。", Label: "颜色" ),
        ["showStatusTool"] = new( "当前工具或演示模式。", Label: "工具" ),
        ["showStatusSize"] = new( "笔画或文字大小、遮盖强度，或聚光灯的放大倍数。", Label: "大小" ),
        ["showStatusContextIndicators"] = new( "适用时显示图像、已移动、颜色配置、点击高亮和活动。", Label: "上下文指示" ),
        ["showStatusToolbarHint"] = new( "如何恢复隐藏的工具栏。", Label: "工具栏提示" ),
        ["showStatusHelp"] = new( "命令和帮助的快捷键。", Label: "帮助" ),
        ["showStatusAbout"] = new( "正在运行的构建；点击可打开关于。", Label: "关于" ),
        [StatusBarNames.InteractiveKey] = new( "关闭时，左键点击会穿透，悬停效果和工具提示会隐藏。", Label: "可交互" ),
        [StatusBarNames.PositionKey] = new( "设置状态栏标签片所在的角落，避开缩放和其他控件。", Label: "位置" ),
        [StatusBarNames.FontSizeKey] = new( "状态栏文字的字号。", "像素", "字号" ),
        [StatusBarNames.PaddingKey] = new( "状态栏文字周围的内边距。", "像素", "内边距" ),
        [StatusBarNames.DotRadiusKey] = new( "色点的半径。", "像素", "色点半径" ),
        [StatusBarNames.BackgroundKey] = new( "填写十六进制颜色，选择无则使用主题。", Label: "背景" ),
        [StatusBarNames.TextKey] = new( "填写十六进制颜色，选择无则使用主题。", Label: "文本颜色" )
    };
}
