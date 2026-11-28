using System.Collections.Immutable;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// Back and Forward between the search results and a result opened from them, and the sidebar's scopes while the box has text. Opening a
/// result keeps the query; Back (Alt+Left, the mouse's back button, or the Back button above the page) returns to the results with their
/// scroll and the opened result focused, and Forward (Alt+Right, the mouse's forward button) opens it again. While a shortcut is being
/// recorded, those keys and buttons record and never navigate.
/// </summary>
internal sealed partial class SearchController
{
    private const double BackHeight = 28;

    private const double BackSpacing = 4;

    private readonly SearchScopeList _scopes = new( );

    private readonly Button _back = new( ) { Name = EditorNames.BackToResults };

    private readonly Border _backBar = new( ) { IsVisible = false };

    /// <summary>What the page pane shows; <see cref="Go"/> is its only writer.</summary>
    internal PaneView View { get; private set; } = new PaneView.Section( );

    /// <summary>The sidebar's list of the results' scopes, which shows in place of the sections while the box has words.</summary>
    internal ListBox Scopes => _scopes.View;

    /// <summary>Whether the page pane shows the search results rather than a section's page.</summary>
    private bool IsShowingResults => View is PaneView.Results;

    /// <summary>The Back button above the page, in the sidebar's words, shown only while an opened result keeps the query.</summary>
    internal Border BackBar( )
    {
        var text = _host.Text( ).Search;
        var glyph = AboutIcons.Back( );
        glyph.Bind( Shape.StrokeProperty, _back.GetObservable( TemplatedControl.ForegroundProperty ) );
        var label = new TextBlock { Text = text.BackToResults, VerticalAlignment = VerticalAlignment.Center };
        _back.Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = BackSpacing, Children = { glyph, label } };
        _back.Theme = CompanionTheme.Kit.GhostButton;
        _back.Height = BackHeight;
        _back.Padding = new Thickness( CompanionTheme.Unit, 0, 1.5 * CompanionTheme.Unit, 0 );
        _back.Margin = new Thickness( -CompanionTheme.Unit, 0, 0, 0 );
        _back.HorizontalAlignment = HorizontalAlignment.Left;
        AutomationProperties.SetName( _back, text.BackToResults );
        ToolTip.SetTip( _back, text.BackHelp );

        _backBar.MaxWidth = SettingsLayout.PageMaxWidth;
        _backBar.Margin = new Thickness( 4 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit, 4 * CompanionTheme.Unit, 0 );
        _backBar.Child = _back;

        return _backBar;
    }

    /// <summary>
    /// The sidebar lists Changed and the sections while the box is empty, and only the scopes of the results while it has text, so Changed
    /// never reads as a heading over the results.
    /// </summary>
    private void ShowSidebar( ImmutableArray<SearchGroup> groups )
    {
        _host.ShowSections( !IsSearching );
        _scopes.View.IsVisible = IsSearching;

        if ( IsSearching )
        {
            _scopes.Show( groups, View.ResultsScope, _host.Text( ).Search );
        }
    }

    /// <summary>
    /// Moves the page pane to the view <paramref name="change"/> leads to; nothing else changes the view. The sidebar follows it: Changed
    /// selects no section, so any section, the one shown before included, opens with one click, and every other view keeps the selected
    /// section's item selected.
    /// </summary>
    internal void Go( PaneEvent change )
    {
        View = View.After( change );
        _host.ShowSelection( );
    }

    /// <summary>
    /// An edit to the query starts the results afresh, which clears Forward. Clearing the box while a result is open keeps that page where
    /// it is and brings the sections back.
    /// </summary>
    private void OnQueryChanged( )
    {
        var opened = View is PaneView.Opened;
        Go( new PaneEvent.QueryEdited( !Words.IsEmpty, IsChangedQuery( Text ) ) );
        var keepPage = opened && View is PaneView.Section;

        if ( !keepPage && AreResultsShown( ) )
        {
            ShowResultsInPlace( );

            return;
        }

        if ( !keepPage )
        {
            _host.ShowPage( );

            return;
        }

        _backBar.IsVisible = false;
        ShowSidebar( [] );
    }

    /// <summary>Whether the pane shows the results view now, which a new query updates in place.</summary>
    private bool AreResultsShown( ) => IsShowingResults && _results is { } results && _host.Pane.Content == results.View;

    /// <summary>Limits the results to <paramref name="scope"/>, or lifts the limit for null, and shows them, leaving any opened result.</summary>
    private void ChooseScope( string? scope )
    {
        if ( IsShowingResultsOf( scope ) )
        {
            return;
        }

        Go( new PaneEvent.ScopeChosen( scope ) );
        _host.ShowPage( );
    }

    /// <summary>Whether the results already show, limited to <paramref name="scope"/>.</summary>
    private bool IsShowingResultsOf( string? scope ) => View is PaneView.Results results && results.Scope == scope;

    /// <summary>Lifts the scope once the results no longer reach its section.</summary>
    private void LiftUnreachedScope( ImmutableArray<SearchGroup> groups )
    {
        if ( View.ResultsScope is { } scope && !groups.Any( group => group.Section == scope ) )
        {
            Go( new PaneEvent.ScopeLifted( ) );
        }
    }

    /// <summary>Returns from an opened result to the results, scrolled as they were, with that result focused.</summary>
    internal bool GoBack( )
    {
        if ( View is not PaneView.Opened opened )
        {
            return false;
        }

        Go( new PaneEvent.Back( ) );
        _host.ShowPage( );
        _host.Pane.UpdateLayout( );
        PageScroll.ScrollTo( _host.Pane, opened.ResultsOffset );
        FocusResult( opened.Result );

        return true;
    }

    /// <summary>Opens again the result Back left; nothing once the query or scope changed.</summary>
    private bool GoForward( )
    {
        if ( View is not PaneView.Results { Ahead: { } ahead } )
        {
            return false;
        }

        _host.Open( ahead );

        return true;
    }

    /// <summary>Focuses Back, as opening a whole section leaves no row to focus while the query is kept.</summary>
    internal void FocusBack( ) => _back.Focus( NavigationMethod.Tab );

    private void FocusResult( SearchResult result )
    {
        if ( _results?.ButtonFor( result ) is { } button )
        {
            button.Focus( NavigationMethod.Directional );

            return;
        }

        Focus( );
    }

    /// <summary>Alt+Left goes back and Alt+Right forward, unless a shortcut is being recorded, which takes them as a chord.</summary>
    internal void OnNavigationKey( object? sender, KeyEventArgs args )
    {
        if ( args.KeyModifiers != KeyModifiers.Alt || _host.IsRecordingShortcut( ) )
        {
            return;
        }

        if ( args.Key == Key.Left && GoBack( ) )
        {
            args.Handled = true;
        }
        else if ( args.Key == Key.Right && GoForward( ) )
        {
            args.Handled = true;
        }
    }

    /// <summary>The mouse's back and forward buttons navigate, unless a shortcut is being recorded, which takes them as MouseBack and MouseForward.</summary>
    internal void OnNavigationButton( object? sender, PointerPressedEventArgs args )
    {
        if ( _host.IsRecordingShortcut( ) )
        {
            return;
        }

        var kind = args.GetCurrentPoint( sender as Visual ).Properties.PointerUpdateKind;

        if ( kind == PointerUpdateKind.XButton1Pressed && GoBack( ) )
        {
            args.Handled = true;
        }
        else if ( kind == PointerUpdateKind.XButton2Pressed && GoForward( ) )
        {
            args.Handled = true;
        }
    }
}

/// <summary>
/// What the search borrows from the window: its words and session, the page pane, and the window's ways to show the pane's content, to
/// make the sidebar follow the view, to list the sections or the scopes, and to open a result; and whether a shortcut is being recorded,
/// which takes the navigation keys and buttons.
/// </summary>
/// <param name="ShowPage">Shows the pane's view: the results through <see cref="SearchController.ShowContent"/>, or the window's pages.</param>
/// <param name="ShowSelection">Makes the sidebar's selection follow the view.</param>
/// <param name="ShowSections">Shows Changed and the sections, or hides them while the results' scopes show.</param>
/// <param name="Open">Opens a result: its section's page with its row revealed, keeping the query for Back.</param>
internal sealed record SearchHost(
    Func<ConfiguratorText> Text,
    SettingsSession Session,
    ScrollViewer Pane,
    Action ShowPage,
    Action ShowSelection,
    Action<bool> ShowSections,
    Action<SearchResult> Open,
    Func<bool> IsRecordingShortcut,
    Func<SearchResult, bool>? IncludeResult = null );
