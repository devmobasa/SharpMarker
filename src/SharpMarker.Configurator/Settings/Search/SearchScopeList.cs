using System.Collections.Immutable;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using SharpMarker.Configurator.Model;
using Tessera;

namespace SharpMarker.Configurator;

/// <summary>
/// The sidebar while the search box has text: "All results" first, then each section that has results, in sidebar order, each with its
/// count. Choosing an entry with a click or the arrow keys limits the results to that section; "All results" lifts the limit. A click on
/// the chosen entry while a result is open returns to its results.
/// </summary>
internal sealed class SearchScopeList
{
    private const char SignatureSeparator = '\n';

    private string _shown = "";

    private readonly QuietUpdate _quiet = new( );

    internal SearchScopeList( )
    {
        View.Name = EditorNames.SearchScopes;
        View.Background = Brushes.Transparent;
        View.BorderThickness = new Thickness( 0 );
        View.Padding = new Thickness( 1.5 * CompanionTheme.Unit, 0 );
        View.SelectionMode = SelectionMode.Single | SelectionMode.AlwaysSelected;
        View.IsVisible = false;
        TesseraKit.ShowKeyboardFocus( View );
        View.SelectionChanged += ( _, _ ) => OnSelectionChanged( );
        View.AddHandler( InputElement.TappedEvent, OnTapped, handledEventsToo: true );

        // The second click of a quick pair is a double tap, which raises no Tapped; it chooses the entry all the same.
        View.AddHandler( InputElement.DoubleTappedEvent, OnTapped, handledEventsToo: true );
    }

    /// <summary>Raised with the chosen section, or null for All results.</summary>
    internal event Action<string?>? Chosen;

    internal ListBox View { get; } = new( );

    /// <summary>
    /// Lists the scopes of <paramref name="groups"/> with <paramref name="scope"/> chosen, null for All results. The entries are made
    /// again only when the sections, their counts or the language change, so choosing a scope never replaces the list it was chosen in.
    /// </summary>
    internal void Show( ImmutableArray<SearchGroup> groups, string? scope, SettingsSearchText text )
    {
        AutomationProperties.SetName( View, text.Scopes );
        var signature = Signature( groups, text );
        _quiet.Run( ( ) => Choose( groups, scope, text, signature ) );
    }

    /// <summary>Makes the entries again when <paramref name="signature"/> differs from the one shown, then selects <paramref name="scope"/>.</summary>
    private void Choose( ImmutableArray<SearchGroup> groups, string? scope, SettingsSearchText text, string signature )
    {
        if ( signature != _shown )
        {
            Fill( groups, text );
            _shown = signature;
        }

        View.SelectedItem = Entry( scope );
    }

    /// <summary>What the entries show: the All results caption, then each section's title and count.</summary>
    private static string Signature( ImmutableArray<SearchGroup> groups, SettingsSearchText text )
    {
        var counts = groups.Select( group => group.Title + SignatureSeparator + group.Results.Length.ToString( CultureInfo.InvariantCulture ) );

        return string.Join( SignatureSeparator, counts.Prepend( text.AllResults ) );
    }

    private void Fill( ImmutableArray<SearchGroup> groups, SettingsSearchText text )
    {
        View.Items.Clear( );
        var all = groups.Sum( group => group.Results.Length );
        var first = NewEntry( EditorNames.SearchScopeAll, null, text.AllResults, all, text );
        first.Margin = new Thickness( 0, 0, 0, CompanionTheme.Unit );
        View.Items.Add( first );
        foreach ( var group in groups )
        {
            View.Items.Add( NewEntry( EditorNames.SearchScope( group.Section ), group.Section, group.Title, group.Results.Length, text ) );
        }
    }

    /// <summary>An entry with its title, trimmed when long, and its count at the end.</summary>
    private static ListBoxItem NewEntry( string name, string? section, string title, int count, SettingsSearchText text )
    {
        var caption = new TextBlock { Text = title, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        var number = new CountBadge( CountKind.Results );
        number.Show( count );
        var content = new Grid { ColumnDefinitions = new ColumnDefinitions( "*,Auto" ), Children = { caption, number } };
        Grid.SetColumn( number, 1 );
        var entry = new ListBoxItem
        {
            Name = name,
            Tag = section,
            Content = content,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Theme = CompanionTheme.Kit.NavigationItem
        };

        AutomationProperties.SetName( entry, text.ScopeName( title, count ) );

        return entry;
    }

    private ListBoxItem? Entry( string? scope ) => View
        .Items.OfType<ListBoxItem>( )
        .FirstOrDefault( entry => Equals( entry.Tag, scope ) );

    private void OnSelectionChanged( )
    {
        if ( !_quiet.IsRunning && View.SelectedItem is ListBoxItem entry )
        {
            Chosen?.Invoke( entry.Tag as string );
        }
    }

    private void OnTapped( object? sender, TappedEventArgs args )
    {
        if ( args.Source is Visual source && source.FindAncestorOfType<ListBoxItem>( true ) is { } entry )
        {
            Chosen?.Invoke( entry.Tag as string );
        }
    }
}
