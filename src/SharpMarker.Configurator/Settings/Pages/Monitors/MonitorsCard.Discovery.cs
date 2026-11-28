using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

internal sealed partial class MonitorsCard
{
    private readonly StackPanel _connected = new( ) { Spacing = CompanionTheme.Unit };

    private MonitorDiscovery? _discovery;

    private bool _across;

    internal void ShowParticipation( bool across )
    {
        if ( _across != across )
        {
            _across = across;
            RefreshConnected( );
        }
    }

    internal void ShowDiscovery( MonitorDiscovery? discovery )
    {
        if ( _discovery == discovery )
        {
            return;
        }

        _discovery = discovery;
        RefreshConnected( );
    }

    private void RefreshConnected( )
    {
        _connected.Children.Clear( );
        if ( _discovery is not { Available: true } discovery )
        {
            var message = _discovery is null ? _text.MonitorDiscoveryUnavailable : _text.MonitorDiscoveryFailed;
            _connected.Children.Add( SettingsLayout.Note( message ) );

            return;
        }

        _connected.Children.Add( SettingsLayout.Note( _text.ConnectedMonitors ) );
        foreach ( var output in discovery.Outputs )
        {
            _connected.Children.Add( ConnectedRow( output ) );
        }
    }

    private Border ConnectedRow( ConnectedOutput output )
    {
        var name = string.IsNullOrEmpty( output.Name ) ? _text.UnnamedMonitor : output.Name;
        var labels = new StackPanel( ) { Spacing = CompanionTheme.Unit };
        labels.Children.Add( SettingsLayout.Labels( name, output.Description ?? "" ) );
        labels.Children.Add( MonitorNote( _text.MonitorDetails( output ) ) );
        labels.Children.Add( MonitorNote( StatusOf( output ) ) );
        if ( output.Role is null && !output.CanJoin && output.Logical is not null )
        {
            labels.Children.Add( MonitorNote( _text.MonitorRebind ) );
        }

        var give = new Button
        {
            Name = MonitorsNames.GiveRole( output.Id ),
            Content = _text.GiveMonitorRole,
            Theme = CompanionTheme.Kit.SecondaryButton,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = output.Role is null,
            IsEnabled = HasIdentity( output ) && !IsNamedByTheDraft( output )
        };
        AutomationProperties.SetName( give, _text.GiveMonitorRoleNamed( name ) );
        give.Click += ( _, _ ) => GiveRole( output, give );

        return SettingsLayout.Row( labels, give );
    }

    /// <summary>Metadata belongs inside a row, aligned with its labels rather than inset like a note below a card.</summary>
    private static TextBlock MonitorNote( string text )
    {
        var note = SettingsLayout.Note( text );
        note.Margin = default;

        return note;
    }

    /// <summary>Whether a role can name the output alone: by its connector name, or by a make and model no other connected monitor has.</summary>
    private bool HasIdentity( ConnectedOutput output ) => !string.IsNullOrEmpty( output.Name ) || HasModelOfItsOwn( output );

    /// <summary>
    /// Whether the output has a make and a model and no other connected monitor has both: a role by them then matches it alone, as the
    /// overlay takes only a role that matches one monitor. Two identical monitors are told apart by their connectors.
    /// </summary>
    private bool HasModelOfItsOwn( ConnectedOutput output ) =>
        !string.IsNullOrEmpty( output.Make ) && !string.IsNullOrEmpty( output.Model ) && !SharesItsModel( output );

    private bool SharesItsModel( ConnectedOutput output )
    {
        if ( _discovery is not { } discovery )
        {
            return false;
        }

        return discovery.Outputs.Any( other => other.Id != output.Id && other.Make == output.Make && other.Model == output.Model );
    }

    /// <summary>
    /// Whether a role in the draft already names the output, which another role would only make ambiguous: the overlay refuses a monitor two
    /// roles match. A discovery resolved from an earlier draft does not show that role yet.
    /// </summary>
    private bool IsNamedByTheDraft( ConnectedOutput output ) => _shown.Roles.Any( role => role.Matches( output.Name, output.Make, output.Model ) );

    private string StatusOf( ConnectedOutput output )
    {
        if ( output.Role is { } role )
        {
            return _text.MonitorRole( role );
        }

        return _across && _shown.IncludeNew && output.CanJoin ? _text.MonitorJoins : _text.MonitorLeftOut;
    }

    /// <summary>Gives the output a role, unless a role in the draft names it already, so a second click on the same output gives nothing.</summary>
    private void GiveRole( ConnectedOutput output, Button button )
    {
        if ( IsNamedByTheDraft( output ) )
        {
            return;
        }

        var role = RoleFor( output );
        button.IsEnabled = false;
        _change( monitors => monitors with { Roles = monitors.Roles.Add( role ) } );
    }

    private MonitorRole RoleFor( ConnectedOutput output )
    {
        var name = string.IsNullOrEmpty( output.Name ) ? output.Model : output.Name;
        if ( string.IsNullOrEmpty( name ) )
        {
            name = MonitorsNames.RolePrefix;
        }

        var unique = name;
        var suffix = 1;
        while ( _shown.Roles.Any( role => role.Name == unique ) )
        {
            unique = name + "-" + suffix.ToString( CultureInfo.InvariantCulture );
            suffix++;
        }

        if ( HasModelOfItsOwn( output ) )
        {
            return new( ) { Name = unique, Make = output.Make, Model = output.Model };
        }

        return new( ) { Name = unique, Output = output.Name };
    }
}
