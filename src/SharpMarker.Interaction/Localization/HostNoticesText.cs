using System.Collections.Frozen;
using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>Notices of the macOS and Windows hosts. The app argument is the build's own name, so no notice names the wrong system.</summary>
public sealed partial class HostNoticesText
{
    public required FrozenDictionary<HostFeature, string> Features { get; init; }

    public required string FeatureUnavailableFormat { get; init; }

    public required string FixedSettingFormat { get; init; }

    public required string UpdatesUnavailableFormat { get; init; }

    public required string UpdateAvailableFormat { get; init; }

    /// <summary>Says that the host named by <paramref name="app"/>, such as "Wayscriber for Windows", has no part that does this.</summary>
    public string FeatureUnavailable( string feature, string app ) =>
        string.Format( CultureInfo.InvariantCulture, FeatureUnavailableFormat, feature, app );

    public string FixedSetting( string app ) =>
        string.Format( CultureInfo.InvariantCulture, FixedSettingFormat, app );

    /// <summary>Says where new versions are, for a build that cannot look for them itself.</summary>
    public string UpdatesUnavailable( string app, string page ) =>
        string.Format( CultureInfo.InvariantCulture, UpdatesUnavailableFormat, app, page );

    /// <summary>The tray entry that opens the page of a newer release.</summary>
    public string UpdateAvailable( string version ) =>
        string.Format( CultureInfo.InvariantCulture, UpdateAvailableFormat, version );

    public static HostNoticesText English { get; } = new( )
    {
        Features = new Dictionary<HostFeature, string>
        {
            [HostFeature.BackgroundSetup] = "Background mode setup",
            [HostFeature.CopyMarkdown] = "Copy as Markdown",
            [HostFeature.SaveBoardMarkdown] = "Save board as Markdown",
            [HostFeature.PasteAsNotes] = "Paste as notes",
            [HostFeature.Clipboard] = "Clipboard access",
            [HostFeature.SessionFiles] = "Session file access",
            [HostFeature.OperationCompletion] = "Operation completion"
        }.ToFrozenDictionary( ),
        FeatureUnavailableFormat = "{0} is unavailable in {1}.",
        FixedSettingFormat = "The daemon and the passthrough chip are not available in {0}.",
        UpdatesUnavailableFormat = "Update checks are unavailable in {0}. Get new versions from {1}.",
        UpdateAvailableFormat = "Update available: {0}"
    };

    public static HostNoticesText SimplifiedChinese { get; } = new( )
    {
        Features = new Dictionary<HostFeature, string>
        {
            [HostFeature.BackgroundSetup] = "后台模式设置",
            [HostFeature.CopyMarkdown] = "复制为 Markdown",
            [HostFeature.SaveBoardMarkdown] = "将画板保存为 Markdown",
            [HostFeature.PasteAsNotes] = "粘贴为便签",
            [HostFeature.Clipboard] = "剪贴板读写",
            [HostFeature.SessionFiles] = "会话文件读写",
            [HostFeature.OperationCompletion] = "操作完成通知"
        }.ToFrozenDictionary( ),
        FeatureUnavailableFormat = "{1} 不支持“{0}”。",
        FixedSettingFormat = "{0} 不提供守护进程和穿透标签片。",
        UpdatesUnavailableFormat = "{0} 无法检查更新。请从 {1} 获取新版本。",
        UpdateAvailableFormat = "有可用更新：{0}"
    };
}
