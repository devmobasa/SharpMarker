namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseCommandPanelText
{
    private static readonly IReadOnlyDictionary<MonitorSwitchTextKey, string> MonitorCaptions = new Dictionary<MonitorSwitchTextKey, string>
    {
        [MonitorSwitchTextKey.MultiMonitorOn] = "已允许切换显示器",
        [MonitorSwitchTextKey.MultiMonitorOff] = "已禁止切换显示器",
        [MonitorSwitchTextKey.SeveralMonitorsOnNextShow] = "跨所选显示器绘图 · 下次打开覆盖层时生效",
        [MonitorSwitchTextKey.SeveralMonitorsOffNextShow] = "一次在一个显示器上绘图 · 下次打开覆盖层时生效",
        [MonitorSwitchTextKey.PagePerMonitorOn] = "在每个显示器上分别选择页面",
        [MonitorSwitchTextKey.PagePerMonitorOff] = "跨显示器共用一个画布",
        [MonitorSwitchTextKey.PagePerMonitorPrerequisite] = " · 跨显示器绘图时生效",
        [MonitorSwitchTextKey.NeedsASecondMonitor] = "需要另一个显示器",
        [MonitorSwitchTextKey.OneMonitorAtATime] = "一次在一个显示器上绘图",
        [MonitorSwitchTextKey.AcrossSelectedMonitors] = "跨所选显示器绘图",
        [MonitorSwitchTextKey.AppliesNextTime] = "下次打开覆盖层时生效"
    };
}
