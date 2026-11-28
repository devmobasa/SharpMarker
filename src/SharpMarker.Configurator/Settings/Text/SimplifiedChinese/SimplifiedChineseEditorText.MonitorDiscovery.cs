namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseEditorText : EditorText
{
    public override string IncludeNewMonitors => "包含新显示器";

    public override string IncludeNewMonitorsNote => "跨显示器显示时，没有匹配角色的显示器将在连接期间加入共享画布，不会保存角色。";

    public override string ConnectedMonitors => "已连接的显示器";

    public override string SavedMonitorRoles => "已保存的角色";

    public override string MonitorDiscoveryUnavailable => "Wayscriber 未运行时，无法发现显示器。";

    public override string MonitorDiscoveryFailed => "无法发现显示器。";

    public override string UnnamedMonitor => "未命名的显示器";

    public override string MonitorJoins => "连接期间加入";

    public override string MonitorLeftOut => "不包含";

    public override string GiveMonitorRole => "为其分配角色";

    public override string MonitorRebind => "匹配不明确。请编辑显示器角色以重新绑定此显示器。";

    protected override string MonitorDetailsFormat => "{0} · 尺寸 {1} × {2} · 缩放 {3:0.##}× · 位置 {4}, {5}";

    protected override string MonitorUnknownGeometryFormat => "{0} · 尺寸和位置不可用 · 缩放 {1:0.##}×";

    protected override string MonitorIdentityUnavailable => "生产方和型号不可用";

    protected override string MonitorRoleFormat => "角色：{0}";

    protected override string GiveMonitorRoleFormat => "为 {0} 分配角色";
}
