using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>
/// The Overlay page's Monitors card: the monitor that keeps the toolbar, or none when it follows the pointer, and each monitor's role with
/// the output it matches, which can be removed, or all forgotten. App supplies a live list of connected monitors and resolves roles.
/// Include-new and explicit role assignments stay in the draft. Every edit goes through <c>change</c>, so the card is part of the draft like any other edit.
/// </summary>
internal sealed partial class MonitorsCard
{
    private readonly EditorText _text;

    private readonly Action<Func<MonitorsConfig, MonitorsConfig>> _change;

    /// <summary>The toolbar choice shares the fixed control column with the generated settings rows.</summary>
    private readonly ComboBox _toolbar = new( ) { Name = MonitorsNames.Toolbar, Width = SettingsTheme.ControlWidth };

    private readonly StackPanel _roles = new( ) { Spacing = CompanionTheme.Unit };

    private readonly ConfirmAction _forget;

    private readonly CheckBox _include = new( )
    {
        Name = MonitorsNames.IncludeNew,
        Theme = CompanionTheme.Kit.Switch,
        HorizontalAlignment = HorizontalAlignment.Right
    };

    private MonitorsConfig _shown = new( );

    /// <summary>Set while the choices are brought up to date, so their selection is no edit.</summary>
    private readonly QuietUpdate _quiet = new( );

    /// <param name="monitors">The monitors settings as the draft holds them now.</param>
    /// <param name="change">Applies an edit to the monitors settings of the draft.</param>
    internal MonitorsCard( Func<MonitorsConfig> monitors, Action<Func<MonitorsConfig, MonitorsConfig>> change, EditorText text, ControlsText controls )
    {
        _text = text;
        _change = change;
        AutomationProperties.SetName( _toolbar, text.ToolbarMonitor );
        _toolbar.SelectionChanged += ( _, _ ) => ChooseToolbar( );

        _forget = new ConfirmAction( controls, MonitorsNames.Forget, text.ForgetMonitors, text.ForgetMonitors, SettingsTheme.ControlHeight,
            Forget )
        { Question = text.ForgetMonitorsQuestion };

        Rows.Children.Add( SettingsLayout.Row( SettingsLayout.Labels( text.ToolbarMonitor, "" ), _toolbar ) );
        AutomationProperties.SetName( _include, text.IncludeNewMonitors );
        _include.IsCheckedChanged += ( _, _ ) =>
        {
            if ( !_quiet.IsRunning )
            {
                _change( settings => settings with { IncludeNew = _include.IsChecked == true } );
            }
        };

        Rows.Children.Add( SettingsLayout.Row( SettingsLayout.Labels( text.IncludeNewMonitors, text.IncludeNewMonitorsNote ), _include ) );
        Rows.Children.Add( _connected );
        Rows.Children.Add( _roles );
        Rows.Children.Add( _forget.Trigger );
        Rows.Children.Add( _forget.Prompt );
        Show( monitors( ) );
    }

    /// <summary>The card's rows, ready to sit in a <see cref="SettingsLayout.Card" />.</summary>
    internal StackPanel Rows { get; } = new( ) { Spacing = CompanionTheme.Unit };

    /// <summary>Brings the choice and the roles up to date with the monitors settings of the draft.</summary>
    internal void Show( MonitorsConfig monitors )
    {
        // An unchanged draft keeps the controls, and the focus on them.
        if ( monitors == _shown && _roles.Children.Count > 0 )
        {
            return;
        }

        _shown = monitors;

        _quiet.Run( ( ) => ShowChoices( monitors ) );
        RefreshConnected( );

        _roles.Children.Clear( );
        if ( !monitors.Roles.IsEmpty )
        {
            _roles.Children.Add( SettingsLayout.Note( _text.SavedMonitorRoles ) );
        }

        foreach ( var role in monitors.Roles )
        {
            _roles.Children.Add( RoleRow( role ) );
        }

        if ( monitors.Roles.IsEmpty )
        {
            _roles.Children.Add( SettingsLayout.Note( _text.NoMonitorRoles ) );
        }

        _forget.SetAvailability( visible: true, enabled: !monitors.Roles.IsEmpty || monitors.Toolbar is not null );
    }

    /// <summary>Forgets every role and the toolbar monitor. That leaves nothing to forget, so the focus moves to the toolbar monitor.</summary>
    private void Forget( )
    {
        _change( settings => settings with { Roles = [], Toolbar = null } );
        _toolbar.Focus( );
    }

    /// <summary>The include-new switch and the toolbar choice as the monitors settings have them.</summary>
    private void ShowChoices( MonitorsConfig monitors )
    {
        _include.IsChecked = monitors.IncludeNew;
        _toolbar.ItemsSource = ToolbarChoices( monitors );
        _toolbar.SelectedIndex = ToolbarIndex( monitors );
    }

    /// <summary>Adds the card's heading, the card and its note to the Overlay page, below its monitors settings.</summary>
    internal void AddTo( StackPanel page )
    {
        page.Children.Add( SettingsLayout.CardTitle( _text.MonitorsTitle ) );
        page.Children.Add( SettingsLayout.Card( Rows ) );
        page.Children.Add( SettingsLayout.Note( _text.MonitorsNote ) );
    }

    /// <summary>
    /// The monitors settings as Changed settings shows them: the toolbar monitor, and how many monitors have a role; none for a value that
    /// holds no monitors settings.
    /// </summary>
    internal static string? Describe( JsonNode? value, EditorText text )
    {
        var monitors = value.Deserialize( ConfigJson.Default.MonitorsConfig );
        if ( monitors is null )
        {
            return null;
        }

        var toolbar = monitors.Toolbar ?? text.ToolbarFollowsPointer;
        var summary = text.MonitorsSummary( toolbar, monitors.Roles.Length );
        if ( monitors.IncludeNew )
        {
            return summary + Environment.NewLine + text.IncludeNewMonitors;
        }

        return summary;
    }

    /// <summary>Scrolls the card into view and focuses the toolbar monitor, as Changed settings and search open a setting.</summary>
    internal void Reveal( )
    {
        PageScroll.BringIntoView( Rows );
        SettingFocus.Focus( _toolbar );
        RowSpotlight.Show( Rows );
    }

    /// <summary>Follows the pointer first, then each role; a toolbar role that names no role is shown too, so it can be chosen away.</summary>
    private string[] ToolbarChoices( MonitorsConfig monitors )
    {
        var names = monitors.Roles.Select( role => role.Name );
        if ( monitors.Toolbar is { } pinned && !monitors.Roles.Any( role => role.Name == pinned ) )
        {
            names = names.Append( pinned );
        }

        return [_text.ToolbarFollowsPointer, .. names];
    }

    private int ToolbarIndex( MonitorsConfig monitors )
    {
        if ( monitors.Toolbar is not { } pinned )
        {
            return 0;
        }

        var choices = ToolbarChoices( monitors );

        return Array.IndexOf( choices, pinned, 1 );
    }

    private void ChooseToolbar( )
    {
        if ( _quiet.IsRunning || _toolbar.SelectedIndex < 0 )
        {
            return;
        }

        var choices = ToolbarChoices( _shown );
        var toolbar = _toolbar.SelectedIndex == 0 ? null : choices[_toolbar.SelectedIndex];
        if ( toolbar != _shown.Toolbar )
        {
            _change( monitors => monitors with { Toolbar = toolbar } );
        }
    }

    /// <summary>A role's name, the output it matches, and Remove.</summary>
    private Border RoleRow( MonitorRole role )
    {
        var remove = new Button { Name = MonitorsNames.Remove( role.Name ), Content = _text.RemoveMonitor, Theme = CompanionTheme.Kit.SecondaryButton };
        AutomationProperties.SetName( remove, _text.RemoveMonitorNamed( role.Name ) );
        remove.Click += ( _, _ ) => _change( monitors => monitors.Without( role.Name ) );
        remove.VerticalAlignment = VerticalAlignment.Center;

        return SettingsLayout.Row( SettingsLayout.Labels( role.Name, Rule( role ) ), remove );
    }

    /// <summary>The output a role matches: its connector, or its make and model.</summary>
    private static string Rule( MonitorRole role ) => string.IsNullOrEmpty( role.Output ) ? $"{role.Make} {role.Model}" : role.Output;
}

/// <summary>The Monitors card's control names, which tests find its controls by.</summary>
internal static class MonitorsNames
{
    internal const string IncludeNew = "MonitorsIncludeNew";

    internal const string RolePrefix = "monitor";

    internal static string GiveRole( uint id ) => "MonitorsGiveRole." + id.ToString( System.Globalization.CultureInfo.InvariantCulture );

    internal const string Toolbar = "MonitorsToolbar";

    internal const string Forget = "MonitorsForget";

    private const string RemovePrefix = "MonitorsRemove.";

    internal static string Remove( string role ) => RemovePrefix + role;
}
