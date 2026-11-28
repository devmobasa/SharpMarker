namespace SharpMarker.Configurator;

public sealed partial class EnglishEditorText : EditorText
{
    public override string IncludeNewMonitors => _changesTransform( "Include new monitors" );

    public override string IncludeNewMonitorsNote => _changesTransform(
        "Across monitors, a monitor without a matching role joins the shared canvas while connected. No role is saved." );

    public override string ConnectedMonitors => _changesTransform( "Connected monitors" );

    public override string SavedMonitorRoles => _changesTransform( "Saved roles" );

    public override string MonitorDiscoveryUnavailable => _changesTransform( "Monitor discovery is unavailable while Wayscriber is not running." );

    public override string MonitorDiscoveryFailed => _changesTransform( "Monitor discovery is unavailable." );

    public override string UnnamedMonitor => _changesTransform( "Unnamed monitor" );

    public override string MonitorJoins => _changesTransform( "Joins while connected" );

    public override string MonitorLeftOut => _changesTransform( "Left out" );

    public override string GiveMonitorRole => _changesTransform( "Give it a role" );

    public override string MonitorRebind => _changesTransform( "The match is ambiguous. Edit the monitor roles to rebind this monitor." );

    protected override string MonitorDetailsFormat => _changesTransform( "{0} · Size {1} × {2} · Scale {3:0.##}× · Position {4}, {5}" );

    protected override string MonitorUnknownGeometryFormat => _changesTransform( "{0} · Size and position unavailable · Scale {1:0.##}×" );

    protected override string MonitorIdentityUnavailable => _changesTransform( "Make and model unavailable" );

    protected override string MonitorRoleFormat => _changesTransform( "Role: {0}" );

    protected override string GiveMonitorRoleFormat => _changesTransform( "Give {0} a role" );
}
