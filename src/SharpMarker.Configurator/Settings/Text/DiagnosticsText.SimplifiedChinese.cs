using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator;

public sealed partial class DiagnosticsText
{
    public static DiagnosticsText SimplifiedChinese { get; } = new( )
    {
        Report = new SimplifiedChineseDoctorText( ),
        CliPath = new SimplifiedChineseCliPathText( ),
        SummarySearch = new( "诊断摘要", "检查 Wayscriber 需要的项目，并打开需要查看的诊断行。" ),
        CommandsSearch = new( "收到的命令", "后台服务收到的最近命令：激活套接字、托盘、门户快捷键、时间和运行结果。" ),
        PerformanceSearch = new( "性能", "帧时间、刷新率预算和最近两分钟的绘制。" ),
        Clear = "清除",
        OpenKeybindings = "在快捷键中打开",
        SetUp = "设置",
        Loading = "正在收集诊断信息…",
        Refresh = "刷新",
        CopyDebugInfo = "复制调试信息",
        CopyDebugInfoHelp = "复制完整的诊断信息，便于排查问题",
        WindowsPreviewHelp = "查看渲染后端、显示器刷新率，以及最近一帧的合成耗时。",
        WindowsPreviewUnavailableFormat = "请从 {0} 打开设置，查看诊断信息。",
        OpenWindowsLogFolder = "打开日志文件夹",
        WindowsLogFolderUnavailableFormat = "无法打开日志文件夹。请确认已启用文件日志，然后重新启动 {0}。",
        WindowsLogWriterUnavailable = "设置无法写入诊断日志。请检查日志设置和配置文件夹权限。",
        WindowsLogRotationBlocked = "日志轮换受阻。请关闭日志查看器并检查配置文件夹权限。部分条目可能会丢失。",
        WindowsLoggingHelpFormat = "将 {0} 和设置的诊断信息写入 Windows 配置文件夹。更改将在各应用下次启动时生效。",
        Unavailable = "设置无法从旁边的 wayscriber 可执行文件获取诊断信息。请在终端中运行 wayscriber --doctor。",
        ClearFailed = "无法清除收到的命令。",
        PerformanceFailed = "无法读取帧时间。",
        CopyValueFormat = "复制{0}",
        LoadFailedFormat = "无法收集诊断信息：{0}"
    };
}
