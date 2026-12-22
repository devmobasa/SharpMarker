using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>The Overlay page's Monitors card: the roles of the monitors taking part, and the monitor that keeps the toolbar.</summary>
public abstract partial class EditorText
{
    public abstract string WindowsPrimaryDisplay { get; }

    public abstract string WindowsDisplay { get; }

    public abstract string WindowsLegacyDisplay( string name );

    public abstract string WindowsUnselectableDisplay( string name, WindowsDisplayIdentityStatus status );

    public abstract string WindowsPreferredDisplayHelp { get; }

    public abstract string WindowsUnavailableDisplay( string name );

    public abstract string MonitorsTitle { get; }

    public abstract string MonitorsNote { get; }

    public abstract string NoMonitorRoles { get; }

    public abstract string ToolbarMonitor { get; }

    public abstract string ToolbarFollowsPointer { get; }

    public abstract string RemoveMonitor { get; }

    /// <summary>What Remove is called for a screen reader: removing the named role.</summary>
    public abstract string RemoveMonitorNamed( string role );

    public abstract string ForgetMonitors { get; }

    public abstract string ForgetMonitorsQuestion { get; }

    /// <summary>The Monitors card under Changed settings: the toolbar monitor, and how many monitors have a role.</summary>
    public abstract string MonitorsSummary( string toolbar, int roles );
}
