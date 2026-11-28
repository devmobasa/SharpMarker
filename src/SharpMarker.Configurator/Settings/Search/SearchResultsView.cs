using System.Collections.Immutable;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// The page pane while the search box has text: the results grouped by section, a count on each group, each result with its label
/// and a short description, and the matched words emphasised. With no results it says so. Down and Up move between results; Up from
/// the first goes back to the box, and Escape clears the search.
/// </summary>
internal sealed class SearchResultsView
{
    internal const string ViewName = "search_results";

    internal const string EmptyName = "search_empty";

    internal const string HintName = "search_hint";

    internal const string ResultPrefix = "search_result_";

    internal const string GroupPrefix = "search_group_";

    private readonly SettingsSearchText _text;

    private const string TemplateInfix = "_template_";

    private const string CardInfix = "_group_";

    private static double LabelSize => CompanionTheme.Type.Body.Size;

    private static double DescriptionSize => CompanionTheme.Type.Description.Size;

    private readonly Dictionary<string, Border> _rows = new( StringComparer.Ordinal );

    private readonly TextBlock _summary;

    private ImmutableArray<string> _words;

    private readonly Action<SearchResult> _open;

    private readonly Action _back;

    private readonly Action _cancel;

    private readonly List<Button> _buttons = [];

    private readonly Dictionary<Button, SearchResult> _results = [];

    /// <param name="found">Every result for the query, grouped by section.</param>
    /// <param name="scope">The section the results are limited to, or null for every section.</param>
    /// <param name="query">The search text.</param>
    /// <param name="open">Opens a result in its section.</param>
    /// <param name="back">Returns focus to the search box.</param>
    /// <param name="cancel">Clears the search.</param>
    internal SearchResultsView( ImmutableArray<SearchGroup> found, string? scope, string query, Action<SearchResult> open, Action back, Action cancel,
        ConfiguratorText text )
    {
        _text = text.Search;
        _open = open;
        _back = back;
        _cancel = cancel;
        View = SettingsLayout.Page( _text.Title, "" );
        View.Name = ViewName;
        _summary = SettingsLayout.Description( "" );
        (( StackPanel ) View.Children[0]).Children.Add( _summary );
        View.AddHandler( InputElement.KeyDownEvent, OnKeyDown );
        Show( found, scope, query );
    }

    internal StackPanel View { get; }

    /// <summary>Whether the view shows its text in this catalogue, so a language switch builds a new one.</summary>
    internal bool IsIn( ConfiguratorText text ) => ReferenceEquals( _text, text.Search );

    /// <summary>
    /// Shows the results of another query or scope in place. A result shown before keeps its row and button, with its matched words
    /// emphasised again, so typing in the search box builds only the rows of results that are new.
    /// </summary>
    internal void Show( ImmutableArray<SearchGroup> found, string? scope, string query )
    {
        _words = SettingsSearch.Words( query );
        var groups = Scoped( found, scope );
        _summary.Text = Summary( groups, scope is not null );
        _summary.IsVisible = _summary.Text.Length > 0;
        View.Children.RemoveRange( 1, View.Children.Count - 1 );
        _buttons.Clear( );
        _results.Clear( );
        if ( groups.IsEmpty )
        {
            View.Children.Add( Empty( query.Trim( ) ) );
        }

        foreach ( var group in groups )
        {
            View.Children.Add( GroupTitle( group ) );
            View.Children.Add( GroupCard( group ) );
        }

        ForgetRowsNotShown( );
    }

    internal IReadOnlyList<Button> Buttons => _buttons;

    /// <summary>Moves focus to the first result; false when there is none.</summary>
    internal bool FocusFirst( )
    {
        if ( _buttons.Count == 0 )
        {
            return false;
        }

        _buttons[0].Focus( NavigationMethod.Directional );

        return true;
    }

    /// <summary>Opens the first result, as Enter in the search box does; false when there is none.</summary>
    internal bool OpenFirst( )
    {
        if ( _buttons.Count == 0 )
        {
            return false;
        }

        _open( _results[_buttons[0]] );

        return true;
    }

    /// <summary>The button that opens <paramref name="result"/>, found by what the result is rather than its text, which an edit can change.</summary>
    internal Button? ButtonFor( SearchResult result )
    {
        var name = ResultName( result );

        return _buttons.FirstOrDefault( button => button.Name == name );
    }

    private static ImmutableArray<SearchGroup> Scoped( ImmutableArray<SearchGroup> groups, string? scope ) =>
        scope is null ? groups : [.. groups.Where( group => group.Section == scope )];

    /// <summary>How many results show, in how many sections; while a scope limits them, the section and its count, such as "Drawing · 3 results".</summary>
    private string Summary( ImmutableArray<SearchGroup> groups, bool scoped )
    {
        if ( scoped && groups is [var only] )
        {
            return _text.ScopeSummary( only.Title, only.Results.Length );
        }

        return _text.Summary( groups.Sum( group => group.Results.Length ), groups.Length );
    }

    private StackPanel Empty( string query )
    {
        var empty = new StackPanel { Spacing = 4, Margin = new Thickness( 2, CompanionTheme.Unit, 0, 0 ) };
        empty.Children.Add( new TextBlock { Name = EmptyName, Text = _text.Empty( query ), TextWrapping = TextWrapping.Wrap } );
        empty.Children.Add( new TextBlock
        {
            Name = HintName,
            Text = _text.Hint,
            Foreground = CompanionTheme.Brushes.TextMuted,
            TextWrapping = TextWrapping.Wrap
        } );

        return empty;
    }

    private TextBlock GroupTitle( SearchGroup group )
    {
        var title = SettingsLayout.CardTitle( _text.GroupTitle( group.Title, group.Results.Length ) );
        title.Name = GroupPrefix + group.Section;

        return title;
    }

    private Border GroupCard( SearchGroup group )
    {
        var rows = new StackPanel( );
        foreach ( var result in group.Results )
        {
            rows.Children.Add( Row( result, group.Title ) );
        }

        SettingsLayout.Separate( rows );

        return SettingsLayout.Card( rows );
    }

    /// <summary>A result's row: the one it had in the last results when it was there, moved here with its text emphasised for the new words.</summary>
    private Border Row( SearchResult result, string section )
    {
        var name = ResultName( result );
        if ( !_rows.TryGetValue( name, out var row ) || IsShown( row ) )
        {
            row = NewRow( name );
            _rows[name] = row;
        }
        else if ( row.Parent is Panel previous )
        {
            previous.Children.Remove( row );
        }

        var button = ( Button ) row.Child!;
        button.Content = Content( result );
        AutomationProperties.SetName( button, _text.ResultName( result.Label, section ) );
        _buttons.Add( button );
        _results[button] = result;

        return row;
    }

    private Border NewRow( string name )
    {
        var button = new Button
        {
            Name = name,
            Theme = CompanionTheme.Kit.GhostButton,
            Padding = new Thickness( 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit ),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            FontWeight = FontWeight.Normal,
            CornerRadius = new CornerRadius( 0 )
        };

        button.Click += ( _, _ ) => _open( _results[button] );

        return new Border { Child = button, BorderBrush = CompanionTheme.Brushes.BorderMuted };
    }

    /// <summary>Whether the row already shows a result of these results, as two results with one name would make it.</summary>
    private bool IsShown( Border row ) => _results.ContainsKey( ( Button ) row.Child! );

    /// <summary>Lets go of the rows of results that no longer show, so a long session of searches keeps only what the last one shows.</summary>
    private void ForgetRowsNotShown( )
    {
        var shown = _buttons
            .Select( button => button.Name! )
            .ToHashSet( StringComparer.Ordinal );

        foreach ( var name in _rows.Keys.Where( name => !shown.Contains( name ) ).ToArray( ) )
        {
            _rows.Remove( name );
        }
    }

    private StackPanel Content( SearchResult result )
    {
        var content = new StackPanel { Spacing = 2 };
        if ( result.Breadcrumb.Length > 0 )
        {
            content.Children.Add( Emphasised( result.Breadcrumb, DescriptionSize, CompanionTheme.Brushes.TextFaint ) );
        }

        content.Children.Add( Emphasised( result.Label, LabelSize, CompanionTheme.Brushes.Text ) );
        if ( result.Description.Length > 0 )
        {
            content.Children.Add( Emphasised( result.Description, DescriptionSize, CompanionTheme.Brushes.TextMuted ) );
        }

        if ( result.Requires.Length > 0 )
        {
            content.Children.Add( Emphasised( result.Requires, DescriptionSize, CompanionTheme.Brushes.TextMuted ) );
        }

        return content;
    }

    /// <summary>Text with each matched word semi-bold in the accent colour.</summary>
    private TextBlock Emphasised( string text, double size, IBrush brush )
    {
        var block = new TextBlock { FontSize = size, Foreground = brush, TextWrapping = TextWrapping.Wrap };
        var from = 0;
        foreach ( var (start, length) in SettingsSearch.Spans( text, _words ) )
        {
            block.Inlines!.Add( new Run( text[from..start] ) );
            block.Inlines.Add( new Run( text.Substring( start, length ) )
            {
                FontWeight = CompanionTheme.Type.BodyStrong.Weight,
                Foreground = CompanionTheme.Brushes.TextAccent
            } );
            from = start + length;
        }

        if ( from < text.Length )
        {
            block.Inlines!.Add( new Run( text[from..] ) );
        }

        return block;
    }

    private static string ResultName( SearchResult result ) => ResultName( result.Kind, result.Section, result.Key );

    /// <summary>The name of a result's button, from what the result found: a section, a setting, a template or a command.</summary>
    internal static string ResultName( SearchKind kind, string section, string key )
    {
        var part = NameParts.Underscored( key );

        return kind switch
        {
            SearchKind.Section => ResultPrefix + part,
            SearchKind.Group => ResultPrefix + section + CardInfix + part,
            SearchKind.Template => ResultPrefix + section + TemplateInfix + part,
            _ => ResultPrefix + section + NameParts.Separator + part
        };
    }

    private void OnKeyDown( object? sender, KeyEventArgs args )
    {
        if ( args.Key == Key.Escape )
        {
            args.Handled = true;
            _cancel( );

            return;
        }

        if ( args.Key is not (Key.Down or Key.Up) || args.Source is not Button button )
        {
            return;
        }

        args.Handled = true;
        Move( _buttons.IndexOf( button ), args.Key == Key.Down ? 1 : -1 );
    }

    private void Move( int from, int step )
    {
        var next = from + step;
        if ( next < 0 )
        {
            _back( );

            return;
        }

        if ( next < _buttons.Count )
        {
            _buttons[next].Focus( NavigationMethod.Directional );
        }
    }
}
