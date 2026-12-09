using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator;

/// <summary>Settings › Diagnostics: its actions and states, and the report's own words in the selected language.</summary>
public abstract class DiagnosticsText
{
    /// <summary>The report's sections, labels and values as the page shows them. Copy debug info always copies English.</summary>
    public abstract DoctorText Report { get; }

    public abstract CliPathText CliPath { get; }

    public abstract SectionText SummarySearch { get; }

    public abstract SectionText CommandsSearch { get; }

    public abstract SectionText PerformanceSearch { get; }

    public abstract string Clear { get; }

    public abstract string OpenKeybindings { get; }

    public abstract string SetUp { get; }

    public abstract string Loading { get; }

    public abstract string Refresh { get; }

    public abstract string CopyDebugInfo { get; }

    public abstract string CopyDebugInfoHelp { get; }

    public abstract string WindowsPreviewHelp { get; }

    public abstract string WindowsPreviewUnavailable { get; }

    public abstract string OpenWindowsLogFolder { get; }

    public abstract string WindowsLogFolderUnavailable { get; }

    public abstract string WindowsLogWriterUnavailable { get; }

    public abstract string WindowsLogRotationBlocked { get; }

    public abstract string WindowsLoggingHelp { get; }

    /// <summary>Says that the overlay executable beside Settings gave no report, and where to get one.</summary>
    public abstract string Unavailable { get; }

    public abstract string ClearFailed { get; }

    public abstract string PerformanceFailed { get; }

    public abstract string CopyValue( string label );

    public abstract string LoadFailed( string detail );
}

public sealed class EnglishDiagnosticsText : DiagnosticsText
{
    private readonly string _copyValue;

    private readonly string _loadFailed;

    public EnglishDiagnosticsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Report = new EnglishDoctorText( transform );
        CliPath = new EnglishCliPathText( transform );
        SummarySearch = new( transform( "Diagnostics summary" ),
            transform( "Check what Wayscriber needs and open each diagnostic row that needs attention." ) );
        CommandsSearch = new( transform( "Commands received" ),
            transform( "The last commands received by the daemon: activation socket, tray, portal shortcuts, times and results." ) );
        PerformanceSearch = new( transform( "Performance" ), transform( "Frame times, refresh-rate budget and the last two minutes of drawing." ) );
        Clear = transform( "Clear" );
        OpenKeybindings = transform( "Open in Keybindings" );
        SetUp = transform( "Set up" );
        Loading = transform( "Collecting diagnostics…" );
        Refresh = transform( "Refresh" );
        CopyDebugInfo = transform( "Copy debug info" );
        CopyDebugInfoHelp = transform( "Copy the whole report as text, ready to paste into a bug report" );
        WindowsPreviewHelp = transform( "See the rendering backend, display refresh rate, and timing of the most recent composed frame." );
        WindowsPreviewUnavailable = WithAppName( transform( "Open Settings from {0} to see its diagnostics." ) );
        OpenWindowsLogFolder = transform( "Open log folder" );
        WindowsLogFolderUnavailable = WithAppName( transform( "The log folder is unavailable. Check that file logging is enabled and restart {0}." ) );
        WindowsLogWriterUnavailable = transform( "Settings could not write its diagnostic log. Check the Logging settings and profile permissions." );
        WindowsLogRotationBlocked = transform( "Log rotation is blocked. Close log viewers and check profile permissions. Some entries may be dropped." );
        WindowsLoggingHelp = WithAppName(
            transform( "Write {0} and Settings diagnostics to the Windows profile. Changes apply the next time each app starts." ) );
        Unavailable = transform( "Settings could not get a report from the wayscriber executable beside it. Run wayscriber --doctor in a terminal." );
        _copyValue = transform( "Copy {0}" );
        _loadFailed = transform( "Diagnostics could not be collected: {0}" );
        ClearFailed = transform( "Could not clear the received commands." );
        PerformanceFailed = transform( "Could not read the frame times." );
    }

    public override DoctorText Report { get; }

    public override CliPathText CliPath { get; }

    public override SectionText SummarySearch { get; }

    public override SectionText CommandsSearch { get; }

    public override SectionText PerformanceSearch { get; }

    public override string Clear { get; }

    public override string OpenKeybindings { get; }

    public override string SetUp { get; }

    public override string Loading { get; }

    public override string Refresh { get; }

    public override string CopyDebugInfo { get; }

    public override string CopyDebugInfoHelp { get; }

    public override string WindowsPreviewHelp { get; }

    public override string WindowsPreviewUnavailable { get; }

    public override string OpenWindowsLogFolder { get; }

    public override string WindowsLogFolderUnavailable { get; }

    public override string WindowsLogWriterUnavailable { get; }

    public override string WindowsLogRotationBlocked { get; }

    public override string WindowsLoggingHelp { get; }

    public override string Unavailable { get; }

    public override string ClearFailed { get; }

    public override string PerformanceFailed { get; }

    public override string CopyValue( string label ) => string.Format( CultureInfo.InvariantCulture, _copyValue, label );

    public override string LoadFailed( string detail ) => string.Format( CultureInfo.InvariantCulture, _loadFailed, detail );

    /// <summary>Names the Windows app in a message that the Windows build alone shows.</summary>
    private static string WithAppName( string template ) => string.Format( CultureInfo.InvariantCulture, template, BuildInfo.ProductName );
}

public sealed class SimplifiedChineseDiagnosticsText : DiagnosticsText
{
    public override DoctorText Report { get; } = new SimplifiedChineseDoctorText( );

    public override CliPathText CliPath { get; } = new SimplifiedChineseCliPathText( );

    public override SectionText SummarySearch { get; } = new( "诊断摘要", "检查 Wayscriber 需要的项目，并打开需要查看的诊断行。" );

    public override SectionText CommandsSearch { get; } = new( "收到的命令", "后台服务收到的最近命令：激活套接字、托盘、门户快捷键、时间和运行结果。" );

    public override SectionText PerformanceSearch { get; } = new( "性能", "帧时间、刷新率预算和最近两分钟的绘制。" );

    public override string Clear => "清除";

    public override string OpenKeybindings => "在快捷键中打开";

    public override string SetUp => "设置";

    public override string Loading => "正在收集诊断信息…";

    public override string Refresh => "刷新";

    public override string CopyDebugInfo => "复制调试信息";

    public override string CopyDebugInfoHelp => "复制完整的诊断信息，便于排查问题";

    public override string WindowsPreviewHelp => "查看渲染后端、显示器刷新率，以及最近一帧的合成耗时。";

    public override string WindowsPreviewUnavailable => $"请从 {BuildInfo.ProductName} 打开设置，查看诊断信息。";

    public override string OpenWindowsLogFolder => "打开日志文件夹";

    public override string WindowsLogFolderUnavailable => $"无法打开日志文件夹。请确认已启用文件日志，然后重新启动 {BuildInfo.ProductName}。";

    public override string WindowsLogWriterUnavailable => "设置无法写入诊断日志。请检查日志设置和配置文件夹权限。";

    public override string WindowsLogRotationBlocked => "日志轮换受阻。请关闭日志查看器并检查配置文件夹权限。部分条目可能会丢失。";

    public override string WindowsLoggingHelp => $"将 {BuildInfo.ProductName} 和设置的诊断信息写入 Windows 配置文件夹。更改将在各应用下次启动时生效。";

    public override string Unavailable => "设置无法从旁边的 wayscriber 可执行文件获取诊断信息。请在终端中运行 wayscriber --doctor。";

    public override string ClearFailed => "无法清除收到的命令。";

    public override string PerformanceFailed => "无法读取帧时间。";

    public override string CopyValue( string label ) => $"复制{label}";

    public override string LoadFailed( string detail ) => $"无法收集诊断信息：{detail}";
}
