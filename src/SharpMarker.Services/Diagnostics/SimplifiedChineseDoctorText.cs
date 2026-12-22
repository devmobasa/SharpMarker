using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Services.Integration;

namespace SharpMarker.Services.Diagnostics;

/// <summary>The report's words for Settings in Simplified Chinese. The command line and Copy debug info stay English.</summary>
public sealed partial class SimplifiedChineseDoctorText : DoctorText
{
    public override string UnfinishedRecording => "未完成的录制";

    public override string RecordingFacts => "{0} · {1:0} 分钟 · {2:0.#} MB";

    public override string ShortcutUnassigned => "已注册，尚未分配按键";

    public override string ShortcutAssignment => "请在桌面的全局快捷键设置中为“显示或隐藏叠层”分配按键。";

    public override string Heading => "Wayscriber 诊断";

    private static CommandText Commands { get; } = new SimplifiedChineseCommandText( );

    public override IReadOnlyDictionary<DoctorSectionId, string> Sections { get; } = SectionCaptions.ToFrozenDictionary( );

    public override IReadOnlyDictionary<DoctorLabel, string> Labels { get; } = LabelCaptions.ToFrozenDictionary( );

    public override IReadOnlyDictionary<DoctorStatus, string> Statuses { get; } = StatusCaptions.ToFrozenDictionary( );

    public override IReadOnlyDictionary<DoctorFeature, string> Features { get; } = FeatureCaptions.ToFrozenDictionary( );

    public override IReadOnlyDictionary<DoctorPathId, string> Paths { get; } = PathCaptions.ToFrozenDictionary( );

    public override IReadOnlyDictionary<SetupFileState, string> FileStates { get; } = FileCaptions.ToFrozenDictionary( );

    public override string Yes => "是";

    public override string No => "否";

    public override string NotSet => "未设置";

    public override string Unknown => "未知";

    public override string Missing => "缺失";

    public override string CommitUnavailable => "不可用";

    public override string WaylandUnset => "没有 Wayland 显示：未设置 WAYLAND_DISPLAY";

    public override string BusUnset => "没有会话总线：未设置 DBUS_SESSION_BUS_ADDRESS";

    public override string TrayHostPresent => "存在";

    public override string TrayHostMissing => "没有 StatusNotifierWatcher；托盘图标会等待它出现";

    public override string NotRunning => "未运行";

    public override string NotCreated => "尚未创建";

    public override string Folder => "文件夹";

    public override string NoChineseFont => "没有已安装的字体能显示中文";

    public override string Required => "必需";

    public override string OverlayNeedsOne => "覆盖层需要 layer-shell 或 xdg-shell";

    public override string NotHyprland => "不是 Hyprland";

    public override string NoTakenKeys => "Hyprland 不会先占用叠层的任何快捷键。";

    public override string RunsSharpMarker => "运行 Wayscriber";

    public override string ListSeparator => "、";

    public override string PartSeparator => " · ";

    public override string Generated( string time ) => $"生成于 {time}";

    public override string ProtocolVersion( uint version ) => "v" + version.ToString( CultureInfo.InvariantCulture );

    public override string Failed( string detail ) => $"失败：{detail}";

    public override string Running( int? processId, string? uptime )
    {
        var process = processId?.ToString( CultureInfo.InvariantCulture ) ?? Unknown;

        return uptime is null ? $"正在运行，进程 {process}" : $"正在运行，进程 {process}，已运行 {uptime}";
    }

    public override string Hours( long hours, long minutes ) => $"{hours} 小时 {minutes} 分";

    public override string Minutes( long minutes ) => $"{minutes} 分";

    public override string Seconds( long seconds ) => $"{seconds} 秒";

    public override string Size( string amount, DoctorSizeUnit unit ) => string.Format( CultureInfo.InvariantCulture, SizeCaptions[unit], amount );

    public override string Modified( string time ) => $"修改于 {time}";

    public override string Languages( string list ) => $"语言：{list}";

    public override string MissingLanguages( string list ) => $"缺少语言数据：{list}";

    public override string MissingEncoders( string list ) => $"没有用于 MP4 回放的 H.264 编码器（{list}）";

    public override string Compositor( DoctorCompositorKind kind, string? version ) =>
        version is null ? CompositorCaptions[kind] : CompositorCaptions[kind] + " " + version;

    public override string CommandLabel( string command ) => Label( Commands, command );
}
