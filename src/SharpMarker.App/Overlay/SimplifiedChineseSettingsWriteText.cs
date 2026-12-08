using System.Collections.Frozen;

namespace SharpMarker.App;

internal sealed class SimplifiedChineseSettingsWriteText : SettingsWriteText
{
    internal override IReadOnlyDictionary<SettingsWriteKind, string> Names { get; } = new Dictionary<SettingsWriteKind, string>
    {
        [SettingsWriteKind.StyleLibrary] = "样式库",
        [SettingsWriteKind.ToolbarPreferences] = "工具栏偏好设置",
        [SettingsWriteKind.OverlayPreferences] = "叠层偏好设置",
        [SettingsWriteKind.Configuration] = "配置",
        [SettingsWriteKind.TourProgress] = "导览进度",
        [SettingsWriteKind.PaletteRecents] = "命令面板最近记录"
    }.ToFrozenDictionary( );
}
