using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator;

/// <summary>
/// The sidebar's search and what the page pane shows: the search box and its words, the index built once for what it names, the results
/// view and the sidebar's scopes, and the pane's view with Back and Forward between the results and a result opened from them. The window
/// shows the sections, the Changed view and a section's page, and opens a result; this decides which of them the pane shows.
/// </summary>
internal sealed partial class SearchController
{
    private readonly SearchHost _host;

    private readonly TextBox _box = new( );

    private SearchResultsView? _results;

    private (ImmutableDictionary<CommandId, ImmutableArray<string>> Bindings, BoardsConfig Boards, StyleLibrary Library, ConfiguratorText Text)? _indexed;

    private ImmutableArray<SearchResult> _index;

    private (string? Query, ImmutableArray<string> Words) _queryWords;

    internal SearchController( SearchHost host )
    {
        _host = host;
        _back.Click += ( _, _ ) => GoBack( );
        _scopes.Chosen += ChooseScope;
        _box.PropertyChanged += ( _, args ) =>
        {
            if ( args.Property == TextBox.TextProperty )
            {
                OnQueryChanged( );
            }
        };

        _box.AddHandler( InputElement.KeyDownEvent, OnSearchKey, RoutingStrategies.Tunnel );
    }

    /// <summary>The text of the search box.</summary>
    internal string Text => _box.Text ?? "";

    /// <summary>Whether the box has words to search for, rather than nothing or the words that ask for Changed.</summary>
    internal bool IsSearching => !IsChangedQuery( Text ) && !Words.IsEmpty;

    /// <summary>The words of the search box, split once per query rather than at every read.</summary>
    private ImmutableArray<string> Words
    {
        get
        {
            var query = Text;
            if ( _queryWords.Query != query )
            {
                _queryWords = (query, SettingsSearch.Words( query ));
            }

            return _queryWords.Words;
        }
    }

    /// <summary>
    /// Everything the search can find, indexed once: again only when what the index names changes, which is the bindings' chords, the board
    /// templates, the style library or the language, and not at every keystroke in the box.
    /// </summary>
    internal ImmutableArray<SearchResult> Index
    {
        get
        {
            var config = _host.Session.Document.Config;
            var text = _host.Text( );
            var key = (config.Keybindings, config.Boards, _host.Session.Styles.Library, text);
            if ( !_indexed.Equals( key ) )
            {
                _index = SettingsSearch.Index( config, text, _host.Session.Styles.Library );
                if ( _host.IncludeResult is { } include )
                {
                    _index = [.. _index.Where( include )];
                }

                _indexed = key;
            }

            return _index;
        }
    }

    /// <summary>The controls the shell keeps across a language switch, which a new shell takes over.</summary>
    internal IEnumerable<Control> ShellControls => [_scopes.View, _box, _backBar];

    /// <summary>The words "changed" and "modified", in either language, ask for the Changed view rather than results.</summary>
    internal static bool IsChangedQuery( string query ) => query.Trim( ).ToLowerInvariant( ) is "changed" or "modified" or "已更改" or "已修改";

    /// <summary>Fills the box for a launch with <c>--search</c>, which shows the results over the launch section.</summary>
    internal void Start( string? search )
    {
        if ( search is not null )
        {
            _box.Text = search;
        }
    }

    /// <summary>The search box, in the sidebar's words.</summary>
    internal TextBox SearchBox( )
    {
        var text = _host.Text( );
        _box.Name = EditorNames.SettingsSearch;
        _box.PlaceholderText = text.Editor.SearchPlaceholder( SettingsShortcuts.FindHint( ) );
        _box.Margin = new Thickness( 1.5 * CompanionTheme.Unit, 0, 1.5 * CompanionTheme.Unit, CompanionTheme.Unit );
        var glyph = AboutIcons.Search( );
        glyph.Stroke = CompanionTheme.Brushes.TextFaint;
        glyph.Margin = new Thickness( CompanionTheme.Unit, 0, 0, 0 );
        _box.InnerLeftContent = glyph;
        SettingsLayout.Labelled( _box, text.Editor.Search );

        return _box;
    }

    /// <summary>
    /// Down enters the results, Enter opens the first, and Escape clears the box. With a result open, Down and Enter return to the
    /// results first.
    /// </summary>
    private void OnSearchKey( object? sender, KeyEventArgs args )
    {
        if ( args.Key == Key.Escape && Text.Length > 0 )
        {
            args.Handled = true;
            Clear( );
        }
        else if ( args.Key == Key.Down && IsSearching )
        {
            args.Handled = true;
            GoBack( );
            _results?.FocusFirst( );
        }
        else if ( args.Key == Key.Enter && IsSearching )
        {
            args.Handled = true;
            GoBack( );
            _results?.OpenFirst( );
        }
    }

    internal void Clear( ) => _box.Text = "";

    private void Cancel( )
    {
        Clear( );
        Focus( );
    }

    /// <summary>Ctrl+F: the box takes focus with its text selected, so typing replaces the last search.</summary>
    internal void Focus( )
    {
        _box.Focus( );
        _box.SelectAll( );
    }

    /// <summary>The first focus when the window opens: the box, with its caret after any launch text, so typing searches at once.</summary>
    internal void FocusAtEnd( )
    {
        _box.Focus( );
        _box.CaretIndex = Text.Length;
    }

    /// <summary>
    /// The sidebar for the search state, the Back button while an opened result keeps the query, and the pane's content: the results, or the
    /// Changed view or the selected section's page, which the window makes.
    /// </summary>
    internal void ShowContent( Func<Control> changes, Func<Control> page )
    {
        var groups = Groups( );
        LiftUnreachedScope( groups );
        ShowSidebar( groups );
        _backBar.IsVisible = View is PaneView.Opened;

        if ( View is PaneView.Changed )
        {
            _results = null;
            _host.Pane.Content = changes( );
        }
        else if ( IsShowingResults )
        {
            ShowResults( groups );
        }
        else
        {
            _results = null;
            _host.Pane.Content = page( );
        }
    }

    /// <summary>Another query while the results show: the sidebar and the results follow in place, from the top, without a layout pass.</summary>
    private void ShowResultsInPlace( )
    {
        var groups = Groups( );
        LiftUnreachedScope( groups );
        ShowSidebar( groups );
        _backBar.IsVisible = View is PaneView.Opened;
        ShowResults( groups );
        _host.Pane.Offset = default;
    }

    /// <summary>The results for the box's words, from the index built once; none without words.</summary>
    private ImmutableArray<SearchGroup> Groups( ) => Words.IsEmpty ? [] : SettingsSearch.Find( Index, Words, _host.Text( ) );

    /// <summary>The results view, updated in place while it stays in the same language.</summary>
    private void ShowResults( ImmutableArray<SearchGroup> groups )
    {
        var text = _host.Text( );
        if ( _results is { } results && results.IsIn( text ) )
        {
            results.Show( groups, View.ResultsScope, Text );
        }
        else
        {
            _results = new SearchResultsView( groups, View.ResultsScope, Text, _host.Open, Focus, Cancel, text );
        }

        _host.Pane.Content = _results.View;
    }
}
