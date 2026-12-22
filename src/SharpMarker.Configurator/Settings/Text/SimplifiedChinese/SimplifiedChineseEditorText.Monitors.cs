using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseEditorText : EditorText
{
    public override string WindowsPrimaryDisplay => "主显示器（自动）";

    public override string WindowsDisplay => "Windows 显示器";

    public override string WindowsLegacyDisplay( string name ) => $"{name}（旧版 Windows 名称）";

    public override string WindowsUnselectableDisplay( string name, WindowsDisplayIdentityStatus status ) => status switch
    {
        WindowsDisplayIdentityStatus.Mirrored => $"{name}（镜像）",
        WindowsDisplayIdentityStatus.Ambiguous => $"{name}（设备标识不明确）",
        _ => $"{name}（无法获取设备标识）"
    };

    public override string WindowsPreferredDisplayHelp =>
        "选择已连接的显示器，并按 Windows 设备标识记住此选择。若名称相同，请核对显示器编号和位置。已保存的显示器不可用时，Windows 会使用主显示器。";

    public override string WindowsUnavailableDisplay( string name ) => $"{name}（不可用）";

    public override string MonitorsTitle => "显示器";

    public override string MonitorsNote => "设置打开时，已连接的显示器会实时刷新。为显示器分配角色可将其保留在启动选项中；角色编辑随本页保存。忘记角色可重新开始。";

    public override string NoMonitorRoles => "尚无显示器分配角色。";

    public override string ToolbarMonitor => "工具栏所在显示器";

    public override string ToolbarFollowsPointer => "跟随指针";

    public override string RemoveMonitor => "移除";

    public override string RemoveMonitorNamed( string role ) => $"移除 {role}";

    public override string ForgetMonitors => "忘记所有显示器";

    public override string ForgetMonitorsQuestion => "忘记所有显示器的角色和工具栏所在显示器？";

    public override string MonitorsSummary( string toolbar, int roles ) => $"工具栏所在显示器：{toolbar}；{roles} 个角色";
}
