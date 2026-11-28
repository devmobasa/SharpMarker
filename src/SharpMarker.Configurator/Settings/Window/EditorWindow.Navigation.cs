using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SharpMarker.Configurator;

/// <summary>
/// The window's side of navigation: the search controller decides what the page pane shows and moves Back and Forward; the window lends it
/// the pane, the sidebar's sections and Changed, and the key and button events, which a shortcut being recorded takes for itself.
/// </summary>
public sealed partial class EditorWindow
{
    /// <summary>The search box, the results and their scopes, and the pane's view with Back and Forward.</summary>
    private readonly SearchController _search;

    private bool IsRecordingShortcut => Bindings?.IsRecording == true;

    private void ListenForNavigation( )
    {
        AddHandler( KeyDownEvent, _search.OnNavigationKey, RoutingStrategies.Tunnel );
        AddHandler( PointerPressedEvent, _search.OnNavigationButton, RoutingStrategies.Tunnel );
        _changedSettings.Click += ( _, _ ) => ShowChangedSettings( );
    }

    /// <summary>What the search borrows from the window: its words, the session, the pane, and the window's ways to show and open pages.</summary>
    private SearchHost SearchHost( ) => new( ( ) => _text, _session, _page, ShowPage, ShowSelection, ShowSections, OpenResult,
        ( ) => IsRecordingShortcut, SearchResultSupported );

    /// <summary>The page pane: the Back button above the page, shown only while an opened result keeps the query.</summary>
    private DockPanel PagePane( )
    {
        var backBar = _search.BackBar( );
        var pane = new DockPanel( );
        DockPanel.SetDock( backBar, Dock.Top );
        pane.Children.Add( backBar );
        pane.Children.Add( _page );

        return pane;
    }

    /// <summary>The sidebar follows the pane's view: Changed selects no section, every other view the selected section.</summary>
    private void ShowSelection( ) => _sections.SelectedItem = _search.View is PaneView.Changed ? null : SidebarItem( _section );

    /// <summary>Changed and the sections show while the box is empty; the search shows the results' scopes in their place.</summary>
    private void ShowSections( bool shown )
    {
        _sections.IsVisible = shown;
        _changedSettings.IsVisible = shown;
    }
}
