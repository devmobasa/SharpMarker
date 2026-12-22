using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class EnglishEditorText : EditorText
{
    public override string WindowsPrimaryDisplay => _changesTransform( "Primary display (automatic)" );

    public override string WindowsDisplay => _changesTransform( "Windows display" );

    public override string WindowsLegacyDisplay( string name ) =>
        string.Format( CultureInfo.InvariantCulture, _changesTransform( "{0} (legacy Windows name)" ), name );

    public override string WindowsUnselectableDisplay( string name, WindowsDisplayIdentityStatus status ) =>
        string.Format( CultureInfo.InvariantCulture, _changesTransform( status switch
        {
            WindowsDisplayIdentityStatus.Mirrored => "{0} (mirrored)",
            WindowsDisplayIdentityStatus.Ambiguous => "{0} (ambiguous identity)",
            _ => "{0} (display identity unavailable)"
        } ), name );

    public override string WindowsPreferredDisplayHelp =>
        _changesTransform( "Choose a display by name and position. The primary display is used while your preferred display is unavailable." );

    public override string WindowsUnavailableDisplay( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _changesTransform( "{0} (unavailable)" ), name );

    public override string MonitorsTitle => _changesTransform( "Monitors" );

    public override string MonitorsNote => _changesTransform( "Connected monitors refresh while Settings is open. Give a monitor a role to keep it in the " +
                                                              "startup choice; role edits are saved with this page. Forgetting roles starts again." );

    public override string NoMonitorRoles => _changesTransform( "No monitor has a role yet." );

    public override string ToolbarMonitor => _changesTransform( "Toolbar monitor" );

    public override string ToolbarFollowsPointer => _changesTransform( "Follows the pointer" );

    public override string RemoveMonitor => _changesTransform( "Remove" );

    public override string RemoveMonitorNamed( string role ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _changesTransform( "Remove {0}" ), role );

    public override string ForgetMonitors => _changesTransform( "Forget all monitors" );

    public override string ForgetMonitorsQuestion => _changesTransform( "Forget every monitor's role and the toolbar monitor?" );

    public override string MonitorsSummary( string toolbar, int roles )
    {
        var format = roles == 1 ? "Toolbar monitor: {0}; {1} role" : "Toolbar monitor: {0}; {1} roles";

        return string.Format( System.Globalization.CultureInfo.InvariantCulture, _changesTransform( format ), toolbar, roles );
    }
}
