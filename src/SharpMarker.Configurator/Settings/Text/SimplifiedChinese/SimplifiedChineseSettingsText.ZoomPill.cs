using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseSettingsText : SettingsText
{
    private static readonly IReadOnlyDictionary<string, SettingText> ZoomSettings = new Dictionary<string, SettingText>( StringComparer.Ordinal )
    {
        [ZoomPillNames.OnlyWhenZoomedKey] = new( "实时桌面处于 100% 时隐藏。缩放或冻结时显示缩放控件。", Label: "仅缩放时显示" ),
        [ZoomPillNames.PositionKey] = new( "设置缩放控件所在的角落。与状态栏位于同一角落时，上下排列。", Label: "位置" ),
        [ZoomPillNames.FontSizeKey] = new(
            $"文本和按钮大小，范围为 {ZoomPillNames.MinimumFontSize} 到 {ZoomPillNames.MaximumFontSize} 像素。", "像素", "字号" ),
        [ZoomPillNames.PaddingKey] = new(
            $"标签片内的间距，范围为 {ZoomPillNames.MinimumPadding} 到 {ZoomPillNames.MaximumPadding} 像素。", "像素", "内边距" ),
        [ZoomPillNames.BackgroundKey] = new( "填写十六进制颜色，选择无则使用主题。", Label: "背景" ),
        [ZoomPillNames.TextKey] = new( "填写十六进制颜色，选择无则使用主题。", Label: "文本颜色" ),
        [ZoomPillNames.FontFamilyKey] = new( "缩放控件的字体。留空则使用界面字体。", Label: "字体族" ),
        [StatusBarNames.FontFamilyKey] = new( "状态栏的字体。留空则使用界面字体。", Label: "字体族" )
    };
}
