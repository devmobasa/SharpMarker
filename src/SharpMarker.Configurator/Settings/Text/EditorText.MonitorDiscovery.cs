using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public abstract partial class EditorText
{
    public abstract string IncludeNewMonitors { get; }

    public abstract string IncludeNewMonitorsNote { get; }

    public abstract string ConnectedMonitors { get; }

    public abstract string SavedMonitorRoles { get; }

    public abstract string MonitorDiscoveryUnavailable { get; }

    public abstract string MonitorDiscoveryFailed { get; }

    public abstract string UnnamedMonitor { get; }

    public abstract string MonitorJoins { get; }

    public abstract string MonitorLeftOut { get; }

    public abstract string GiveMonitorRole { get; }

    public abstract string MonitorRebind { get; }

    protected abstract string MonitorDetailsFormat { get; }

    protected abstract string MonitorUnknownGeometryFormat { get; }

    protected abstract string MonitorIdentityUnavailable { get; }

    protected abstract string MonitorRoleFormat { get; }

    protected abstract string GiveMonitorRoleFormat { get; }

    public string MonitorRole( string role ) => string.Format( CultureInfo.InvariantCulture, MonitorRoleFormat, role );

    public string GiveMonitorRoleNamed( string name ) => string.Format( CultureInfo.InvariantCulture, GiveMonitorRoleFormat, name );

    public string MonitorDetails( ConnectedOutput output )
    {
        var identity = string.Join( ' ', new[] { output.Make, output.Model }.Where( value => !string.IsNullOrEmpty( value ) ) );
        if ( identity.Length == 0 )
        {
            identity = MonitorIdentityUnavailable;
        }

        if ( output.Logical is not { } logical )
        {
            return string.Format( CultureInfo.InvariantCulture, MonitorUnknownGeometryFormat, identity, output.Scale );
        }

        return string.Format( CultureInfo.InvariantCulture, MonitorDetailsFormat, identity, logical.Width, logical.Height,
            output.Scale, logical.X, logical.Y );
    }
}
