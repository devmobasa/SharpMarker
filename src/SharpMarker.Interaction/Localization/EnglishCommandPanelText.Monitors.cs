namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishCommandPanelText
{
    private static readonly IReadOnlyDictionary<MonitorSwitchTextKey, string> MonitorCaptions = new Dictionary<MonitorSwitchTextKey, string>
    {
        [MonitorSwitchTextKey.MultiMonitorOn] = "Switching monitors allowed",
        [MonitorSwitchTextKey.MultiMonitorOff] = "Switching monitors disabled",
        [MonitorSwitchTextKey.SeveralMonitorsOnNextShow] = "Across selected monitors · applies next time the overlay opens",
        [MonitorSwitchTextKey.SeveralMonitorsOffNextShow] = "One monitor at a time · applies next time the overlay opens",
        [MonitorSwitchTextKey.PagePerMonitorOn] = "Choose pages separately on each monitor",
        [MonitorSwitchTextKey.PagePerMonitorOff] = "One shared canvas across monitors",
        [MonitorSwitchTextKey.PagePerMonitorPrerequisite] = " · applies when drawing across monitors",
        [MonitorSwitchTextKey.NeedsASecondMonitor] = "Needs a second monitor",
        [MonitorSwitchTextKey.OneMonitorAtATime] = "One monitor at a time",
        [MonitorSwitchTextKey.AcrossSelectedMonitors] = "Across selected monitors",
        [MonitorSwitchTextKey.AppliesNextTime] = "Applies next time the overlay opens"
    };
}
