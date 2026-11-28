using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

public sealed partial class EditorWindow
{
    private readonly Button _changedSettings = new( ) { Name = LocalNames.ChangedView, Theme = CompanionTheme.Kit.GhostButton };

    private readonly SettingsSidebar _sidebar;

    /// <summary>The changes the Changed view shows, which a refresh compares with to know whether to build it again.</summary>
    private SettingsChangeSummary? _changesShown;

    /// <summary>Changed sits in line with the sections below it: the same height and padding, so its title and badge align with theirs.</summary>
    private Button ChangedButton( )
    {
        _changedSettings.Margin = new Thickness( 1.5 * CompanionTheme.Unit, 0, 1.5 * CompanionTheme.Unit, CompanionTheme.Unit / 2 );
        _changedSettings.Padding = new Thickness( 1.5 * CompanionTheme.Unit, 0 );
        _changedSettings.Height = CompanionTheme.Metrics.ControlHeight;
        _changedSettings.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _changedSettings.VerticalContentAlignment = VerticalAlignment.Center;

        return _changedSettings;
    }

    private void ShowChangedSettings( )
    {
        _search.Clear( );
        _search.Go( new PaneEvent.ChangedChosen( ) );
        ShowPage( );
    }

    private void RefreshChanges( )
    {
        var changes = Snapshot.Changes;
        var total = changes.Total;
        _changedSettings.Content = _sidebar.ChangedContent( _changedSettings, total );
        AutomationProperties.SetName( _changedSettings, _text.Editor.ChangedSection( _text.Editor.Changed, total ) );
        _sidebar.Refresh( changes, RefreshSidebarName );

        // The view is built again only for a revision with other changes, so a refresh that changed nothing keeps its focus and scroll.
        if ( _search.View is PaneView.Changed && !ReferenceEquals( changes, _changesShown ) )
        {
            ShowChanges( changes );
        }
    }

    /// <summary>The Changed view for a new revision's changes, scrolled where the view was.</summary>
    private void ShowChanges( SettingsChangeSummary changes )
    {
        var offset = _page.Offset;
        _page.Content = ChangesPage( changes );
        _page.Offset = offset;
    }

    private StackPanel ChangesPage( SettingsChangeSummary changes )
    {
        _changesShown = changes;
        // A changed row is described as its own row describes its value, so its page is built; the status catches up with it afterwards.
        if ( BuildMissingPages( changes.Rows.Select( row => row.Section ) ) )
        {
            RefreshStatusLater( );
        }

        var page = SettingsLayout.Page( _text.Editor.Changed, "" );
        var shortcuts = changes.Shortcuts;
        if ( changes.Total == 0 )
        {
            page.Children.Add( SettingsLayout.Note( _text.Editor.EverythingDefault ) );
        }

        foreach ( var group in changes.Rows.GroupBy( row => row.Section ) )
        {
            page.Children.Add( SettingsLayout.CardTitle( SettingsCatalog.Title( group.Key, _text ) ) );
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
            var link = new Button { Name = LocalNames.Shortcuts, Content = _text.Editor.ChangedShortcuts( shortcuts ), Theme = CompanionTheme.Kit.GhostButton };
            link.Click += ( _, _ ) =>
            {
                _search.Clear( );
                ShowSection( ConfiguratorSections.Keybindings );
                Bindings?.ShowModified( );
            };

            page.Children.Add( link );
        }

        return page;
    }

    private Border ChangedRow( string section, string key )
    {
        var metadata = SettingsCatalog.Setting( section, key, _text );
        var label = metadata.Label ?? SettingsCatalog.Caption( key, _text );
        var current = DescribeChange( section, key, Current( section, key ) );
        var fallback = DescribeChange( section, key, SettingsDefaults.DefaultOf( section, key ) );
        var labels = SettingsLayout.Labels( label, "" );
        labels.Children.Add( new TextBlock { Text = current, TextWrapping = Avalonia.Media.TextWrapping.Wrap } );
        labels.Children.Add( new TextBlock { Text = _text.Controls.DefaultCaption( fallback ), Foreground = CompanionTheme.Brushes.TextMuted } );
        var open = new Button { Name = LocalNames.ChangedPrefix + FieldNames.Of( section, key ), Content = labels, Theme = CompanionTheme.Kit.GhostButton };
        open.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        open.Click += ( _, _ ) =>
        {
            _search.Clear( );
            ShowSection( section );
            UpdateLayout( );
            RevealSetting( section, key );
        };

        var reset = new Button { Name = ResetName( section, key ), Content = "↺", Theme = CompanionTheme.Kit.GhostButton };
        AutomationProperties.SetName( reset, _text.Controls.ResetSetting( label ) );
        ToolTip.SetTip( reset, _text.Controls.DefaultValue( fallback ) );
        reset.Click += ( _, _ ) => ResetChangedSetting( section, key );

        return SettingsLayout.Row( open, reset );
    }

    private string DescribeChange( string section, string key, JsonNode? value )
    {
        if ( section == ToolbarLayoutSettings.Section && ToolbarLayoutSettings.Rows.FirstOrDefault( row => row.Key == key ) is { } layoutRow )
        {
            return ToolbarLayoutsCard.Describe( layoutRow, value, _session.Document.Config.Toolbar, _text );
        }

        if ( section == ConfiguratorSections.Boards && key == BoardKeys.Start )
        {
            var id = value?.GetValue<string>( );

            return id is null ? _text.Boards.DefaultModeBoard : BoardCaption( id );
        }

        if ( ConfiguratorSettings.IsMonitorsCard( section, key ) )
        {
            return MonitorsCard.Describe( value, _text.Editor ) ?? ChangeCaption( value );
        }

        if ( _pages.GetValueOrDefault( section )?.Describe( key, value ) is { } described )
        {
            return described;
        }

        return ChangeCaption( value );
    }

    private string BoardCaption( string id ) => _session.Document.Config.Boards.Templates.FirstOrDefault( board => board.Id == id )?.Name ??
        _text.Boards.Shipped.GetValueOrDefault( id, id );

    private string ChangeCaption( JsonNode? value )
    {
        if ( value is JsonValue scalar )
        {
            if ( scalar.TryGetValue<bool>( out var on ) )
            {
                return on ? _text.Controls.On : _text.Controls.Off;
            }

            if ( scalar.TryGetValue<string>( out var text ) )
            {
                return string.IsNullOrEmpty( text ) ? _text.Controls.Empty : text;
            }
        }

        return value?.ToJsonString( ) ?? _text.Controls.Empty;
    }

    /// <summary>A reset from the Changed view: the setting goes back to its default and the focus to the row that takes its place.</summary>
    private void ResetChangedSetting( string section, string key )
    {
        var place = _changesShown?.Rows.IndexOf( (section, key) ) ?? 0;
        if ( section == ToolbarLayoutSettings.Section && ToolbarLayoutSettings.Rows.FirstOrDefault( row => row.Key == key ) is { } row )
        {
            EditToolbarConfig( toolbar => toolbar.WithValueEverywhere( row.Setting, new ToolbarConfig( ).Shared( row.Setting ) ) );
        }
        else
        {
            ResetSetting( section, key, focusField: false );
            if ( section is ConfiguratorSections.Boards or RenderProfileNames.Section )
            {
                Rebuild( );
            }
        }

        FocusChangedRow( place );
    }

    /// <summary>
    /// Focuses the reset of the row now at <paramref name="place"/>, or of the last row, or else the link to the changed shortcuts or Changed
    /// itself, so a keyboard user resetting row after row goes on from where they were.
    /// </summary>
    private void FocusChangedRow( int place )
    {
        var changes = Snapshot.Changes;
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

        if ( _page.Content is not Control page || !FocusNamed( page, name ) )
        {
            _changedSettings.Focus( NavigationMethod.Directional );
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
