using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// The page of a section without a page of its own, generated from the configuration's JSON shape and the catalogue: one row per setting
/// with its control, modified marker and notes, gathered into cards that may fold or sit on tabs, and the page's reset at the top. The page
/// keeps each row in one place. The window asks it to show the draft in its controls, to dim the rows that do nothing now, to mark and count
/// what differs from the defaults, and to reveal a setting or a card.
/// </summary>
internal sealed partial class GeneratedSettingsPage : ISettingsPage
{
    private readonly GeneratedPageHost _host;

    private readonly Dictionary<string, SettingRow> _rows = new( StringComparer.Ordinal );

    /// <summary>
    /// A setting's row as the page keeps it: the control that takes the focus, the controls that hold it and its inner editors, how it shows
    /// a value the draft holds and describes one, the row and its marker, the setting's place in the catalogue, and the notes below its label
    /// that name the switch or the choice it needs.
    /// </summary>
    private sealed record SettingRow( Control Primary, Control[] Views, Action<JsonNode?>? Show, Func<JsonNode?, string> Describe,
        SettingMarker Marker, SettingStructure Structure, RowNotes Notes );

    /// <summary>The notes below a row's label: the switch and the choice it needs, each with what it names; none where it needs neither.</summary>
    private sealed record RowNotes( (string Parent, TextBlock Note)? Prerequisite, (ChoicePrerequisite Choice, TextBlock Note)? Choice );

    /// <param name="settings">The section's settings as the snapshot holds them, one row for each the catalogue shows.</param>
    internal GeneratedSettingsPage( string section, JsonObject settings, GeneratedPageHost host, bool embedded = false )
    {
        Section = section;
        _host = host;
        Prompt = PagePrompt( );

        if ( embedded )
        {
            View = new StackPanel { Spacing = CompanionTheme.Unit };
        }
        else
        {
            var description = host.DescribeSection?.Invoke( section ) ?? SettingsCatalog.SectionDescription( section, Text );
            View = SettingsLayout.Page( SettingsCatalog.Title( section, Text ), description, Prompt.View );
        }

        AddAboveCards( );
        var targetOf = AddTabs( );
        var cards = AddRows( settings );
        AddSettingCards( cards, targetOf );
        host.Below( section, View, targetOf );
    }

    /// <summary>Rows without a heading, tabs or cards, for <see cref="RowsOnly"/>.</summary>
    private GeneratedSettingsPage( string section, IEnumerable<KeyValuePair<string, JsonNode?>> settings, GeneratedPageHost host )
    {
        Section = section;
        _host = host;
        Prompt = PagePrompt( );
        View = new StackPanel( );
        BareRows = [.. BuildRows( settings ).SelectMany( row => row.Controls )];
    }

    /// <summary>The rows of some of a section's settings, in the order of the keys, for a page that puts them on a card of its own.</summary>
    internal static GeneratedSettingsPage RowsOnly( string section, IEnumerable<string> keys, ConfigSnapshot snapshot, GeneratedPageHost host ) =>
        new( section, keys.Select( key => KeyValuePair.Create( key, snapshot.Value( section, key ) ) ), host );

    internal string Section { get; }

    /// <summary>The rows built by <see cref="RowsOnly"/>, each with what it keeps below it, in order; empty for a page with cards.</summary>
    internal IReadOnlyList<Control> BareRows { get; } = [];

    internal StackPanel View { get; }

    Control ISettingsPage.View => View;

    GeneratedSettingsPage ISettingsPage.Rows => this;

    bool ISettingsPage.Reveal( string key ) => RevealSetting( key );

    string? ISettingsPage.Describe( string key, JsonNode? value ) => Describe( key, value );

    /// <summary>Shows the dot and reset on the rows that differ from their defaults, and enables the page's reset when it has something to do.</summary>
    void ISettingsPage.Refresh( SettingsSession session )
    {
        RefreshMarkers( session.Snapshot );
        Prompt.Refresh( );
    }

    /// <summary>The page's reset at the top: every setting of the section back to its default, once confirmed.</summary>
    private ResetPrompt Prompt { get; }

    /// <summary>Each setting's main control, which a language switch reads raw drafts from and the focus is found among.</summary>
    internal IEnumerable<Control> Fields => _rows.Values.Select( row => row.Primary );

    /// <summary>Each setting's whole control, and the one below its row if any, where a composite keeps its inner editors.</summary>
    internal IEnumerable<Control> FieldViews => _rows.Values.SelectMany( row => row.Views );

    private ConfiguratorText Text => _host.Text;

    /// <summary>The window's shared snapshot of the draft.</summary>
    internal ConfigSnapshot Snapshot => _host.Snapshot( );

    /// <summary>The main control of a setting of the page; none for a key without a row.</summary>
    internal Control? Field( string key ) => _rows.GetValueOrDefault( key )?.Primary;

    /// <summary>A value of a setting as its own row describes it, as the Changed view shows it; none for a key without a row.</summary>
    private string? Describe( string key, JsonNode? value ) =>
        _rows.GetValueOrDefault( key )?.Describe( value ) ?? _host.DescribeSetting?.Invoke( Section, key, value );

    /// <summary>The rows of the settings the catalogue shows, by the card each belongs to, with what a row keeps below it.</summary>
    private Dictionary<string, StackPanel> AddRows( JsonObject settings )
    {
        var cards = new Dictionary<string, StackPanel>( StringComparer.Ordinal );
        foreach ( var (key, controls) in BuildRows( settings ) )
        {
            var group = SettingsCatalog.Structure( Section, key ).Group;
            if ( !cards.TryGetValue( group, out var target ) )
            {
                target = new StackPanel( );
                cards.Add( group, target );
            }

            target.Children.AddRange( controls );
        }

        return cards;
    }

    /// <summary>Each setting the catalogue shows, in order, with its row and what the row keeps below it.</summary>
    private IEnumerable<(string Key, Control[] Controls)> BuildRows( IEnumerable<KeyValuePair<string, JsonNode?>> settings )
    {
        var metadata = ConfigJson.Default.AppConfig.Properties.Single( property => property.Name == Section );
        var type = ConfigJson.Default.GetTypeInfo( metadata.PropertyType )!;
        foreach ( var (key, value) in settings )
        {
            if ( !ConfiguratorSettings.HasRow( Section, key ) || !ToolbarLayoutSettings.IsGenericRow( Section, key ) )
            {
                continue;
            }

            if ( _host.IncludeSetting?.Invoke( Section, key ) == false )
            {
                continue;
            }

            var property = type.Properties.Single( candidate => candidate.Name == key );
            var (row, parts) = AddSetting( key, value, property.PropertyType );
            if ( parts.Below is { } below )
            {
                below.Margin = BelowMargin( row );

                yield return (key, [row, below]);
            }
            else
            {
                yield return (key, [row]);
            }
        }
    }

    /// <summary>Details below a row, such as a filename example or theme cards, line up with the row's content, indented with it.</summary>
    private static Thickness BelowMargin( Border row ) =>
        new( row.Margin.Left + row.Padding.Left, 0, row.Margin.Right + row.Padding.Right, row.Padding.Bottom );

    /// <summary>One setting's row and control: the registry's control or the one its type suggests, named, kept and marked.</summary>
    private (Border Row, FieldParts Parts) AddSetting( string key, JsonNode? value, Type type )
    {
        var section = Section;
        var text = SettingsCatalog.Setting( section, key, Text );
        var label = SettingRowBuilder.Label( section, key, Text );
        var context = new FieldContext( section, key, label, value, type, text.Unit, SettingsDefaults.DefaultOf( section, key ),
            _host.Changer( section, key ) );

        var parts = FieldHints.Add( _host.Create( context ), context, text.Description, Text );
        var describe = parts.Describe ?? (shown => SettingMarker.Describe( parts.Primary, key, shown, text.Unit, Text ));
        Control[] views = parts.Below is { } below ? [parts.View, below] : [parts.View];
        parts.Primary.LostFocus += ( _, _ ) =>
        {
            _host.EndEdit( );
            RefreshField( key );
        };

        var (built, notes) = MarkedRow( key, text, parts );
        _rows[key] = new SettingRow( parts.Primary, views, parts.Show, describe, built.Marker, SettingsCatalog.Structure( section, key ), notes );

        if ( parts.Below is { } details )
        {
            built.Marker.ListenForMenuRequests( details );
        }

        return (built.Row, parts);
    }

    /// <summary>
    /// A row with its modified marker, whose default is what a new configuration holds, as the control would show it; with the notes below
    /// its label that name the switch and the choice it needs.
    /// </summary>
    private (SettingRowBuilder.Built Built, RowNotes Notes) MarkedRow( string key, SettingText text, FieldParts parts )
    {
        var fallback = SettingsDefaults.DefaultOf( Section, key );
        var shown = parts.Describe?.Invoke( fallback ) ?? SettingMarker.Describe( parts.Primary, key, fallback, text.Unit, Text );
        var notes = new RowNotes( null, null );
        var built = SettingRowBuilder.Build( Section, key, parts.Primary, parts.View, shown, ( ) => _host.ResetSetting( Section, key ), Text,
            labels => notes = AddSettingNotes( labels, key ), parts.Description );

        return (built, notes);
    }

    private ResetPrompt PagePrompt( ) => new( Text.Controls, EditorNames.ResetPage( Section ), Text.Editor.ResetPage, SettingsTheme.ControlHeight,
        ( ) => SettingsSections.ModifiedOnPage( _host.Snapshot( ), Section ), ( ) => _host.Snapshot( ).Stamp, ( ) => _host.ResetPage( Section ) );
}
