using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>What the Changed view borrows from the window that shows it.</summary>
internal sealed record ChangedSettingsHost(
    Func<ConfiguratorText> Text,
    Func<ConfigSnapshot> Snapshot,
    SettingsSidebar Sidebar,
    ScrollViewer Pane,
    IReadOnlyDictionary<string, ISettingsPage> Pages,
    Action<IEnumerable<string>> EnsurePages,
    Action OpenModifiedShortcuts,
    Action<string, string> OpenSetting,
    Action<string, string> ResetSetting );

/// <summary>The sidebar's Changed button and the page that lists every setting that differs from its default.</summary>
internal sealed class ChangedSettingsView
{
    private readonly ChangedSettingsHost _host;

    private readonly Button _button = new( ) { Name = LocalNames.ChangedView, Theme = CompanionTheme.Kit.GhostButton };

    /// <summary>The changes the Changed view shows, which a refresh compares with to know whether to build it again.</summary>
    private SettingsChangeSummary? _changesShown;

    internal ChangedSettingsView( ChangedSettingsHost host )
    {
        _host = host;
    }

    internal Button Button => _button;

    /// <summary>Changed sits in line with the sections below it: the same height and padding, so its title and badge align with theirs.</summary>
    internal Button CreateButton( )
    {
        _button.Margin = new Thickness( 1.5 * CompanionTheme.Unit, 0, 1.5 * CompanionTheme.Unit, CompanionTheme.Unit / 2 );
        _button.Padding = new Thickness( 1.5 * CompanionTheme.Unit, 0 );
        _button.Height = CompanionTheme.Metrics.ControlHeight;
        _button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _button.VerticalContentAlignment = VerticalAlignment.Center;

        return _button;
    }

    internal void Refresh( bool shown, Action<ListBoxItem, string, int> refreshSidebarName )
    {
        var changes = _host.Snapshot( ).Changes;
        var total = changes.Total;
        var text = _host.Text( );
        _button.Content = _host.Sidebar.ChangedContent( _button, total );
        AutomationProperties.SetName( _button, text.Editor.ChangedSection( text.Editor.Changed, total ) );
        _host.Sidebar.Refresh( changes, refreshSidebarName );

        // The view is built again only for a revision with other changes, so a refresh that changed nothing keeps its focus and scroll.
        if ( shown && !ReferenceEquals( changes, _changesShown ) )
        {
            ShowChanges( changes );
        }
    }

    internal StackPanel Page( SettingsChangeSummary changes )
    {
        _changesShown = changes;
        // A changed row is described as its own row describes its value, so its page is built; the status catches up with it afterwards.
        _host.EnsurePages( changes.Rows.Select( row => row.Section ) );

        var text = _host.Text( );
        var page = SettingsLayout.Page( text.Editor.Changed, "" );
        var shortcuts = changes.Shortcuts;
        if ( changes.Total == 0 )
        {
            page.Children.Add( SettingsLayout.Note( text.Editor.EverythingDefault ) );
        }

        foreach ( var group in changes.Rows.GroupBy( row => row.Section ) )
        {
            page.Children.Add( SettingsLayout.CardTitle( SettingsCatalog.Title( group.Key, text ) ) );
            var contents = new StackPanel( );
            foreach ( var (_, key) in group )
            {
                contents.Children.Add( ChangedRow( group.Key, key ) );
            }

            SettingsLayout.Separate( contents );
            page.Children.Add( SettingsLayout.Card( contents ) );
        }

        if ( shortcuts > 0 )
        {
            var link = new Button { Name = LocalNames.Shortcuts, Content = text.Editor.ChangedShortcuts( shortcuts ), Theme = CompanionTheme.Kit.GhostButton };
            link.Click += ( _, _ ) => _host.OpenModifiedShortcuts( );
            page.Children.Add( link );
        }

        return page;
    }

    /// <summary>The Changed view for a new revision's changes, scrolled where the view was.</summary>
    private void ShowChanges( SettingsChangeSummary changes )
    {
        var offset = _host.Pane.Offset;
        _host.Pane.Content = Page( changes );
        _host.Pane.Offset = offset;
    }

    private Border ChangedRow( string section, string key )
    {
        var text = _host.Text( );
        var metadata = SettingsCatalog.Setting( section, key, text );
        var label = metadata.Label ?? SettingsCatalog.Caption( key, text );
        var current = DescribeChange( section, key, _host.Snapshot( ).Value( section, key ) );
        var fallback = DescribeChange( section, key, SettingsDefaults.DefaultOf( section, key ) );
        var labels = SettingsLayout.Labels( label, "" );
        labels.Children.Add( new TextBlock { Text = current, TextWrapping = Avalonia.Media.TextWrapping.Wrap } );
        labels.Children.Add( new TextBlock { Text = text.Controls.DefaultCaption( fallback ), Foreground = CompanionTheme.Brushes.TextMuted } );
        var open = new Button { Name = LocalNames.ChangedPrefix + FieldNames.Of( section, key ), Content = labels, Theme = CompanionTheme.Kit.GhostButton };
        open.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        open.Click += ( _, _ ) => _host.OpenSetting( section, key );

        var reset = new Button { Name = ResetName( section, key ), Content = "↺", Theme = CompanionTheme.Kit.GhostButton };
        AutomationProperties.SetName( reset, text.Controls.ResetSetting( label ) );
        ToolTip.SetTip( reset, text.Controls.DefaultValue( fallback ) );
        reset.Click += ( _, _ ) => ResetChangedSetting( section, key );

        return SettingsLayout.Row( open, reset );
    }

    private string DescribeChange( string section, string key, JsonNode? value )
    {
        if ( _host.Pages.GetValueOrDefault( section )?.Describe( key, value ) is { } described )
        {
            return described;
        }

        return ChangeCaption( value );
    }

    private string ChangeCaption( JsonNode? value )
    {
        var text = _host.Text( );
        if ( value is JsonValue scalar )
        {
            if ( scalar.TryGetValue<bool>( out var on ) )
            {
                return on ? text.Controls.On : text.Controls.Off;
            }

            if ( scalar.TryGetValue<string>( out var textValue ) )
            {
                return string.IsNullOrEmpty( textValue ) ? text.Controls.Empty : textValue;
            }
        }

        return value?.ToJsonString( ) ?? text.Controls.Empty;
    }

    /// <summary>A reset from the Changed view: the setting goes back to its default and the focus to the row that takes its place.</summary>
    private void ResetChangedSetting( string section, string key )
    {
        var place = _changesShown?.Rows.IndexOf( (section, key) ) ?? 0;
        _host.ResetSetting( section, key );
        FocusChangedRow( place );
    }

    /// <summary>
    /// Focuses the reset of the row now at <paramref name="place"/>, or of the last row, or else the link to the changed shortcuts or Changed
    /// itself, so a keyboard user resetting row after row goes on from where they were.
    /// </summary>
    private void FocusChangedRow( int place )
    {
        var changes = _host.Snapshot( ).Changes;
        if ( !ReferenceEquals( changes, _changesShown ) )
        {
            ShowChanges( changes );
        }

        var name = LocalNames.Shortcuts;
        if ( !changes.Rows.IsEmpty )
        {
            var (section, key) = changes.Rows[Math.Clamp( place, 0, changes.Rows.Length - 1 )];
            name = ResetName( section, key );
        }

        if ( _host.Pane.Content is not Control page || !FocusNamed( page, name ) )
        {
            _button.Focus( NavigationMethod.Directional );
        }
    }

    private static bool FocusNamed( Control page, string name ) => page
        .GetLogicalDescendants( )
        .OfType<Button>( )
        .FirstOrDefault( button => button.Name == name )
        ?.Focus( NavigationMethod.Directional ) == true;

    private static string ResetName( string section, string key ) => LocalNames.ResetPrefix + FieldNames.Of( section, key );
}

file static class LocalNames
{
    internal const string ChangedView = "changed_settings";

    internal const string ChangedPrefix = "changed_";

    internal const string ResetPrefix = "changed_reset_";

    internal const string Shortcuts = "changed_shortcuts";
}
