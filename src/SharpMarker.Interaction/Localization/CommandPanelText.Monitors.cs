namespace SharpMarker.Interaction.Localization;

public enum MonitorSwitchTextKey
{
    MultiMonitorOn, MultiMonitorOff, SeveralMonitorsOnNextShow, SeveralMonitorsOffNextShow,
    PagePerMonitorOn, PagePerMonitorOff, PagePerMonitorPrerequisite, NeedsASecondMonitor,
    OneMonitorAtATime, AcrossSelectedMonitors, AppliesNextTime
}

public abstract partial class CommandPanelText
{
    public IReadOnlyDictionary<MonitorSwitchTextKey, string> MonitorSwitches { get; }
}
