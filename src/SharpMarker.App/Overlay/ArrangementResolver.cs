using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.App;

/// <summary>
/// Turns the monitor settings and the connected outputs into the monitors one showing covers. Role matching stays here: Platform reports
/// outputs and Interaction never sees roles. A role that matches more than one output, or an output another role already took, is
/// refused rather than guessed. IncludeNew admits only outputs matching no role and never authors those choices.
/// </summary>
internal static class ArrangementResolver
{
    /// <summary>A role's name for an output that reports no connector name.</summary>
    private const string UnnamedRolePrefix = "monitor-";

    /// <summary>
    /// The monitors chosen, or none for Single where one monitor is connected or no role matches, and the settings with roles filled in when
    /// they had none.
    /// </summary>
    internal sealed record Resolution( MonitorArrangement? Arrangement, MonitorsConfig? Filled );

    /// <summary>Settings gets the same unambiguous role resolution as a showing, without filling or saving roles.</summary>
    internal static MonitorDiscovery Discover( MonitorsConfig settings, ImmutableArray<ConnectedMonitor> connected )
    {
        var taking = Match( settings.Roles, connected, requireLogical: false );
        var outputs = connected.Select( monitor => Describe( monitor, settings.Roles, taking ) );

        return new( MonitorDiscoveryProtocol.Version, true, [.. outputs] );
    }

    private static ConnectedOutput Describe( ConnectedMonitor monitor, ImmutableArray<MonitorRole> roles, ImmutableArray<MonitorTaking> taking )
    {
        MonitorRect? logical = null;
        if ( monitor.HasLogicalGeometry )
        {
            var bounds = monitor.Logical;
            logical = new( ( int ) bounds.Left, ( int ) bounds.Top, ( int ) bounds.Width, ( int ) bounds.Height );
        }

        var role = taking.FirstOrDefault( candidate => candidate.Id == monitor.Id ).Role;
        var canJoin = monitor.HasLogicalGeometry && !roles.Any( candidate => IsMatch( candidate, monitor ) );

        return new( monitor.Id, monitor.Name, monitor.Description, monitor.Make, monitor.Model, logical, monitor.Scale, role, canJoin );
    }

    /// <summary>
    /// The first showing with no roles gives every connected monitor a role, by connector name, or by make and model where there is none.
    /// </summary>
    internal static Resolution Resolve( MonitorsConfig settings, ImmutableArray<ConnectedMonitor> connected )
    {
        if ( connected.Length < 2 )
        {
            return new( null, null );
        }

        var filled = settings.Roles.IsEmpty && !settings.IncludeNew ? settings with { Roles = RolesFor( connected ) } : null;
        var roles = (filled ?? settings).Roles;
        var taking = Match( roles, connected );
        if ( settings.IncludeNew )
        {
            taking = [.. taking, .. NewMonitors( roles, connected )];
        }

        var arrangement = taking.IsEmpty ? null : new MonitorArrangement( taking ) { ToolbarRole = ToolbarRole( settings, taking ) };

        return new( arrangement, filled );
    }

    /// <summary>Only outputs that match no rule may join temporarily. Ambiguous rules remain refused.</summary>
    private static IEnumerable<MonitorTaking> NewMonitors( ImmutableArray<MonitorRole> roles, ImmutableArray<ConnectedMonitor> connected ) =>
        connected
            .Where( monitor => monitor.HasLogicalGeometry && !roles.Any( role => IsMatch( role, monitor ) ) )
            .Select( monitor => new MonitorTaking( monitor.Id, null ) );

    /// <summary>The role that keeps the toolbar, while its monitor takes part.</summary>
    private static string? ToolbarRole( MonitorsConfig settings, ImmutableArray<MonitorTaking> taking ) =>
        taking.Any( monitor => monitor.Role == settings.Toolbar ) ? settings.Toolbar : null;

    private static ImmutableArray<MonitorRole> RolesFor( ImmutableArray<ConnectedMonitor> connected )
    {
        var ordered = connected
            .OrderBy( monitor => monitor.Logical.Left )
            .ThenBy( monitor => monitor.Logical.Top )
            .ToArray( );

        var roles = ImmutableArray.CreateBuilder<MonitorRole>( ordered.Length );
        for ( var index = 0; index < ordered.Length; index++ )
        {
            roles.Add( RoleFor( ordered[index], index ) );
        }

        return roles.ToImmutable( );
    }

    private static MonitorRole RoleFor( ConnectedMonitor monitor, int index )
    {
        if ( !string.IsNullOrEmpty( monitor.Name ) )
        {
            return new( ) { Name = monitor.Name, Output = monitor.Name };
        }

        var name = UnnamedRolePrefix + (index + 1).ToString( CultureInfo.InvariantCulture );

        return new( ) { Name = name, Make = monitor.Make, Model = monitor.Model };
    }

    /// <summary>Each role's output, in role order; a role matching none, or more than one, takes no part.</summary>
    private static ImmutableArray<MonitorTaking> Match(
        ImmutableArray<MonitorRole> roles, ImmutableArray<ConnectedMonitor> connected, bool requireLogical = true )
    {
        var taken = ImmutableArray.CreateBuilder<MonitorTaking>( );
        foreach ( var role in roles )
        {
            var matches = connected
                .Where( monitor => IsMatch( role, monitor ) )
                .ToArray( );

            if ( matches is [var only] && (!requireLogical || only.HasLogicalGeometry) && roles.Count( candidate => IsMatch( candidate, only ) ) == 1 )
            {
                taken.Add( new( only.Id, role.Name ) );
            }
        }

        return taken.ToImmutable( );
    }

    /// <summary>A connector name matches exactly; otherwise both the make and the model must.</summary>
    private static bool IsMatch( MonitorRole role, ConnectedMonitor monitor ) => role.Matches( monitor.Name, monitor.Make, monitor.Model );
}
