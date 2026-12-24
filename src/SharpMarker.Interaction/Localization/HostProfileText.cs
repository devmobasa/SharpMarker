using System.Collections.Frozen;
using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>Why the macOS and Windows hosts could not read or save a file of their settings profile.</summary>
public sealed partial class HostProfileText
{
    public required FrozenDictionary<HostSetting, string> Settings { get; init; }

    public required string NotLoadedFormat { get; init; }

    public required string NotReloadedFormat { get; init; }

    public required string NotSavedFormat { get; init; }

    public required string TourStaysOffFormat { get; init; }

    public required string ReloadedMeanwhile { get; init; }

    public required string FileKeptFormat { get; init; }

    public required string FileNotSavedFormat { get; init; }

    public required string StylesNotSavedFormat { get; init; }

    public required string OriginalKeptFormat { get; init; }

    public required string DefaultsWithCopyFormat { get; init; }

    public required string DefaultsUntilFixedFormat { get; init; }

    public required string UnreadableFormat { get; init; }

    public required string Busy { get; init; }

    public string NotLoaded( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, NotLoadedFormat, reason );

    public string NotReloaded( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, NotReloadedFormat, reason );

    public string NotSaved( string setting, string reason ) =>
        string.Format( CultureInfo.InvariantCulture, NotSavedFormat, setting, reason );

    public string TourStaysOff( string file, string problem ) =>
        string.Format( CultureInfo.InvariantCulture, TourStaysOffFormat, file, problem );

    public string FileKept( string file ) =>
        string.Format( CultureInfo.InvariantCulture, FileKeptFormat, file );

    public string FileNotSaved( string file, string problem ) =>
        string.Format( CultureInfo.InvariantCulture, FileNotSavedFormat, file, problem );

    public string StylesNotSaved( string problem ) =>
        string.Format( CultureInfo.InvariantCulture, StylesNotSavedFormat, problem );

    public string OriginalKept( string file, string problem ) =>
        string.Format( CultureInfo.InvariantCulture, OriginalKeptFormat, file, problem );

    public string DefaultsWithCopy( string file, string copy, string problem ) =>
        string.Format( CultureInfo.InvariantCulture, DefaultsWithCopyFormat, file, copy, problem );

    public string DefaultsUntilFixed( string file, string problem ) =>
        string.Format( CultureInfo.InvariantCulture, DefaultsUntilFixedFormat, file, problem );

    public string Unreadable( string problem ) =>
        string.Format( CultureInfo.InvariantCulture, UnreadableFormat, problem );

    public static HostProfileText English { get; } = new( )
    {
        Settings = new Dictionary<HostSetting, string>
        {
            [HostSetting.Toolbar] = "toolbar",
            [HostSetting.Overlay] = "overlay choices",
            [HostSetting.PaletteRecents] = "palette recents",
            [HostSetting.Configuration] = "settings",
            [HostSetting.Styles] = "styles",
            [HostSetting.TourProgress] = "tour progress",
            [HostSetting.ReleaseNotice] = "What's new",
            [HostSetting.RecoveryNotice] = "recovery acknowledgment"
        }.ToFrozenDictionary( ),
        NotLoadedFormat = "Could not load the settings. {0}",
        NotReloadedFormat = "Could not reload the settings. {0}",
        NotSavedFormat = "Could not save the {0}. {1}",
        TourStaysOffFormat = "{0} could not be used and is kept unchanged; the tour stays off ({1}).",
        ReloadedMeanwhile = "Settings changed during reload; retry the edit against the reloaded profile.",
        FileKeptFormat = "{0} is kept unchanged; fix or remove it to save again.",
        FileNotSavedFormat = "{0} could not be saved: {1}.",
        StylesNotSavedFormat = "The style library cannot be saved: {0}",
        OriginalKeptFormat = "{0} could not be used and its original bytes were kept ({1}).",
        DefaultsWithCopyFormat = "{0} could not be used, so its defaults apply; a copy is kept as {1} ({2}).",
        DefaultsUntilFixedFormat = "{0} could not be used and is kept unchanged; its defaults apply until it is fixed ({1}).",
        UnreadableFormat = "The Windows profile could not be read consistently ({0}).",
        Busy = "A Windows settings file is changing or held by another process."
    };

    public static HostProfileText SimplifiedChinese { get; } = new( )
    {
        Settings = new Dictionary<HostSetting, string>
        {
            [HostSetting.Toolbar] = "工具栏",
            [HostSetting.Overlay] = "叠层选项",
            [HostSetting.PaletteRecents] = "命令面板的最近记录",
            [HostSetting.Configuration] = "设置",
            [HostSetting.Styles] = "样式",
            [HostSetting.TourProgress] = "导览进度",
            [HostSetting.ReleaseNotice] = "更新内容",
            [HostSetting.RecoveryNotice] = "恢复副本提示的状态"
        }.ToFrozenDictionary( ),
        NotLoadedFormat = "无法加载设置。{0}",
        NotReloadedFormat = "无法重新加载设置。{0}",
        NotSavedFormat = "无法保存{0}。{1}",
        TourStaysOffFormat = "无法使用 {0}，文件保持不变；导览不会启动（{1}）。",
        ReloadedMeanwhile = "重新加载期间设置已更改；请在重新加载后重试。",
        FileKeptFormat = "{0} 保持不变；请修复或删除该文件后再保存。",
        FileNotSavedFormat = "无法保存 {0}：{1}。",
        StylesNotSavedFormat = "无法保存样式库：{0}",
        OriginalKeptFormat = "无法使用 {0}，已保留其原始内容（{1}）。",
        DefaultsWithCopyFormat = "无法使用 {0}，因此采用默认值；副本已保留为 {1}（{2}）。",
        DefaultsUntilFixedFormat = "无法使用 {0}，文件保持不变；修复之前采用默认值（{1}）。",
        UnreadableFormat = "无法完整读取 Windows 配置文件夹（{0}）。",
        Busy = "某个 Windows 设置文件正在更改或被其他进程占用。"
    };
}
