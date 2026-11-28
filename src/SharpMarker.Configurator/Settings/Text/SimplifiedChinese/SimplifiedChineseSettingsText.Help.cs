using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>The Help overlay's Simplified Chinese setting labels, descriptions and units.</summary>
public sealed partial class SimplifiedChineseSettingsText : SettingsText
{
    private static readonly IReadOnlyDictionary<string, SettingText> HelpSettings = new Dictionary<string, SettingText>( StringComparer.Ordinal )
    {
        [HelpOverlayNames.FontSize] = new( "设置基础标签字号；标题和快捷键标记会随之缩放。", "像素", "字号" ),
        [HelpOverlayNames.LineHeight] = new( "帮助中每一行的高度。", "像素", "行高" ),
        [HelpOverlayNames.Padding] = new( "设置帮助面板内现有内容周围的额外留白。", "像素", "内边距" ),
        [HelpOverlayNames.Background] = new( "填写十六进制颜色，选择无则使用主题。", Label: "背景" ),
        [HelpOverlayNames.BorderColor] = new( "填写十六进制颜色，选择无则使用主题。", Label: "边框颜色" ),
        [HelpOverlayNames.BorderWidth] = new( "设置内侧边框的宽度。0 表示隐藏。", "像素", "边框宽度" ),
        [HelpOverlayNames.TextColor] = new( "填写帮助文本的十六进制颜色，选择无则保留各主题颜色。", Label: "文本颜色" )
    };
}
