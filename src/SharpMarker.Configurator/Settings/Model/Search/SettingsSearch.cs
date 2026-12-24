using System.Collections.Immutable;
using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Model;

/// <summary>What a search result is, which says how to open it.</summary>
internal enum SearchKind
{
    /// <summary>A whole section, found by its title or description.</summary>
    Section,

    /// <summary>A shortcut-editing suggestion on the Keybindings page.</summary>
    Action,

    /// <summary>A titled card of related settings.</summary>
    Group,

    /// <summary>One setting row, by its section and JSON key.</summary>
    Setting,

    /// <summary>A board template, by its id.</summary>
    Template,

    /// <summary>A bindable command, by its id.</summary>
    Command,

    /// <summary>A quick-colour palette, by its place in the style library.</summary>
    Palette,

    /// <summary>A preset slot, by its number.</summary>
    Slot,

    /// <summary>A named preset, by its place in the style library.</summary>
    Preset,

    /// <summary>The Toolbar page's Layouts card, or one of a layout's rows in it, by its key.</summary>
    Layout,

    /// <summary>A palette or saved-session library management control, revealed by its owning page.</summary>
    LibraryAction
}

/// <summary>One thing the search can find: what to show for it, where it lives, and the text the words are matched against.</summary>
internal sealed record SearchResult( string Section, SearchKind Kind, string Label, string Description, string Key, string Text )
{
    internal string Breadcrumb { get; init; } = "";

    internal string Requires { get; init; } = "";

    /// <summary>The canonical English label the ranking also matches, worked out once when the index is built.</summary>
    internal string EnglishLabel { get; init; } = "";

    /// <summary>The selected language's and the English keywords, which rank above a word of the description.</summary>
    internal string Keywords { get; init; } = "";
}

/// <summary>The results in one section, in the order the sidebar lists the sections.</summary>
internal sealed record SearchGroup( string Section, string Title, ImmutableArray<SearchResult> Results );

/// <summary>
/// The Settings search, with no UI: an index of section titles, setting rows, board templates and bindable commands, built from the
/// edited configuration so it knows the current chords and template names, and the matching rules. A query is split into words, and
/// an item matches when every word starts a word of its text, ignoring case, so "pen" finds Pen but not "opens".
/// </summary>
internal static class SettingsSearch
{
    /// <summary>The words of <paramref name="query"/>: runs of non-space characters, each once, in lower case.</summary>
    internal static ImmutableArray<string> Words( string query ) =>
    [
        .. query
            .Split( ' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries )
            .Select( word => word.ToLowerInvariant( ) )
            .Distinct( )
    ];

    /// <summary>The results for <paramref name="query"/>, grouped by section; nothing for a query with no words.</summary>
    internal static ImmutableArray<SearchGroup> Find( AppConfig config, string query, ConfiguratorText text, StyleLibrary? library = null )
    {
        var words = Words( query );

        return words.IsEmpty ? [] : Find( Index( config, text, library ), words, text );
    }

    /// <summary>The results for these words in an index built before, grouped by section; nothing for no words.</summary>
    internal static ImmutableArray<SearchGroup> Find( ImmutableArray<SearchResult> index, ImmutableArray<string> words, ConfiguratorText text )
    {
        if ( words.IsEmpty )
        {
            return [];
        }

        return
        [
            .. index
                .Where( result => Matches( result.Text, words ) )
                .GroupBy( result => SettingsSections.PageOf( result.Section ) )
                .Select( group => new SearchGroup( group.Key, SettingsCatalog.Title( group.Key, text ), Ranked( group, words ) ) )
        ];
    }

    /// <summary>Whether every word starts a word of <paramref name="text"/>, ignoring case.</summary>
    internal static bool Matches( string text, ImmutableArray<string> words ) => words.All( word => WordStarts( text, word ).Any( ) );

    /// <summary>The parts of <paramref name="text"/> that any word matches, as start and length, in order and without overlap.</summary>
    internal static ImmutableArray<(int Start, int Length)> Spans( string text, ImmutableArray<string> words )
    {
        var marked = new bool[text.Length];
        foreach ( var word in words )
        {
            MarkOccurrences( text, word, marked );
        }

        return Runs( marked );
    }

    /// <summary>Every item the search can find, in the sidebar's order of sections.</summary>
    internal static ImmutableArray<SearchResult> Index( AppConfig config, ConfiguratorText text, StyleLibrary? library = null )
    {
        var snapshot = new ConfigSnapshot( config );
        var results = ImmutableArray.CreateBuilder<SearchResult>( );
        foreach ( var section in SettingsSections.Order )
        {
            results.Add( WithEnglishLabel( SectionItem( section, text ), text.CanonicalSearch ) );

            foreach ( var owner in SettingsSections.OnPage( section ) )
            {
                results.AddRange( ItemsOf( snapshot, library ?? StyleLibrary.BuiltIns, owner, text )
                    .Select( result => WithEnglishLabel( result, text.CanonicalSearch ) ) );
            }
        }

        return results.ToImmutable( );
    }

    private static IEnumerable<SearchResult> ItemsOf( ConfigSnapshot snapshot, StyleLibrary library, string section, ConfiguratorText text )
    {
        if ( section == ConfiguratorSections.Presets )
        {
            return PresetsSearch.Items( library, text.Presets, text.CanonicalSearch.Presets );
        }

        if ( section == ConfiguratorSections.Boards )
        {
            return BoardItems( snapshot.Config.Boards, text );
        }

        if ( section == ConfiguratorSections.Keybindings )
        {
            return CommandItems( snapshot.Config, text );
        }

        if ( section == ConfiguratorSections.Diagnostics )
        {
            return DiagnosticsSearch.Items( text );
        }

        if ( section is ConfiguratorSections.Background or ConfiguratorSections.WhatsNew )
        {
            return [];
        }

        return SettingItems( section, snapshot.Section( section ), text );
    }

    private static SearchResult SectionItem( string section, ConfiguratorText text )
    {
        var title = SettingsCatalog.Title( section, text );
        var description = SettingsCatalog.SectionDescription( section, text );
        var english = text.CanonicalSearch.Section( section );

        return new SearchResult( section, SearchKind.Section, title, description, section, Join( title, description, english.Title, english.Description ) );
    }

    private static IEnumerable<SearchResult> SettingItems( string section, JsonObject settings, ConfiguratorText text )
    {
        var shown = settings
            .Where( pair => ConfiguratorSettings.HasRow( section, pair.Key ) )
            .ToArray( );

        foreach ( var group in shown.Select( pair => SettingsCatalog.Structure( section, pair.Key ).Group ).Distinct( StringComparer.Ordinal ) )
        {
            var metadata = SettingsCatalog.Group( section, group, text.Settings, text.Structure );
            var canonical = SettingsCatalog.Group( section, group, text.CanonicalSearch.Settings, text.CanonicalSearch.Structure );

            yield return new SearchResult( section, SearchKind.Group, metadata.Title, metadata.Description, group,
                Join( metadata.Title, metadata.Description, canonical.Title, canonical.Description ) );
        }

        if ( section == StylePreviewNames.Drawing )
        {
            var preview = SettingsSearchMetadata.Preview( text.Previews );
            var english = SettingsSearchMetadata.Preview( text.CanonicalSearch.Previews );
            var aliases = Join( text.Previews.Keywords, text.CanonicalSearch.Previews.Keywords );

            yield return new SearchResult( section, SearchKind.Setting, preview.Title, preview.Description, StylePreviewNames.Key,
                Join( preview.Title, preview.Description, english.Title, english.Description, aliases ) );
        }

        foreach ( var (key, _) in shown.Where( pair => IsOwnResult( section, pair.Key ) ) )
        {
            yield return SettingItem( section, key, text );
        }

        if ( section == SettingNames.Session )
        {
            var selected = text.SavedSessions;
            var canonical = text.CanonicalSearch.SavedSessions;

            yield return new SearchResult( section, SearchKind.LibraryAction, selected.ClearTools, selected.Title, SavedSessionsNames.ClearTools,
                Join( selected.ClearTools, canonical.ClearTools ) );
        }

        if ( section == ToolbarLayoutSettings.Section )
        {
            foreach ( var item in ToolbarLayoutsSearch.Items( text ) )
            {
                yield return item;
            }
        }
    }

    /// <summary>Whether a generic row has a result of its own kind: not the grids' rows, and not the hidden-items row the items grid names.</summary>
    private static bool IsOwnResult( string section, string key ) =>
        ToolbarLayoutSettings.IsGenericRow( section, key ) && !ToolbarLayoutSettings.IsItemsRow( section, key );

    private static SearchResult SettingItem( string section, string key, ConfiguratorText uiText )
    {
        var text = SettingsCatalog.Setting( section, key, uiText );
        var label = text.Label ?? SettingsCatalog.Caption( key, uiText );

        var aliases = LanguageAliases( section, key, uiText.Interface );
        if ( section == DragSettingNames.Drawing && key == DragSettingNames.Hints )
        {
            aliases = Join( aliases, uiText.Keybindings.Drags.HintKeywords, uiText.CanonicalSearch.Drags.HintKeywords );
        }

        var english = uiText.CanonicalSearch.Setting( section, key );
        var keywords = Join( text.Keywords ?? "", uiText.CanonicalSearch.Settings.Setting( section, key ).Keywords ?? "" );
        var structure = SettingsCatalog.Structure( section, key );
        var group = SettingsCatalog.Group( section, structure.Group, uiText.Settings, uiText.Structure );
        var prerequisite = PrerequisiteCaption( section, structure, uiText );

        return new SearchResult( section, SearchKind.Setting, label, text.Description, key,
            Join( label, text.Description, key, aliases, english.Label, english.Description, keywords ) )
        {
            Keywords = keywords,
            Breadcrumb = SettingsCatalog.Title( SettingsSections.PageOf( section ), uiText ) + StructureNames.BreadcrumbSeparator + group.Title,
            Requires = prerequisite
        };
    }

    /// <summary>What a result needs: the choice it needs set to one value, or else the switch it needs on, or nothing.</summary>
    private static string PrerequisiteCaption( string section, SettingStructure structure, ConfiguratorText text )
    {
        if ( structure.Choice is { } choice )
        {
            var value = ChoiceCaptions.Caption( choice.Parent, choice.Token, text.Choices );
            var chosen = LabelOf( section, choice.Parent, text );
            if ( structure.Requires is { } needed )
            {
                return text.Structure.RequiresSwitchAndChoice( LabelOf( section, needed, text ), chosen, value );
            }

            return text.Structure.RequiresChosen( chosen, value );
        }

        if ( structure.Requires is not { } key )
        {
            return "";
        }

        return text.Structure.Requires( LabelOf( section, key, text ) );
    }

    private static string LabelOf( string section, string key, ConfiguratorText text ) =>
        SettingsCatalog.Setting( section, key, text ).Label ?? SettingsCatalog.Caption( key, text );

    private static string LanguageAliases( string section, string key, InterfaceText text )
    {
        if ( section == UiLanguageNames.Section && key == UiLanguageNames.Language )
        {
            return Join( text.SearchKeywords, UiLanguageNames.RecoveryAliases );
        }

        return "";
    }

    /// <summary>The Boards page's own settings, which its rows name by the same keys, and a result for each board template.</summary>
    private static IEnumerable<SearchResult> BoardItems( BoardsConfig boards, ConfiguratorText uiText )
    {
        foreach ( var key in BoardKeys.All )
        {
            yield return SettingItem( ConfiguratorSections.Boards, key, uiText );
        }

        var shipped = SharpMarker.Services.Previews.StylePreviewRenderer.ShippedBoards;
        var definitions = shipped.Select( board => boards.Templates.FirstOrDefault( template => template.Id == board.Id ) ??
            board with { Name = uiText.Boards.Shipped[board.Id] } );
        var templates = definitions.Concat( boards.Templates.Where( template => shipped.All( board => board.Id != template.Id ) ) );
        foreach ( var template in templates )
        {
            var name = string.IsNullOrWhiteSpace( template.Name ) ? uiText.Boards.UnnamedTemplate : template.Name;
            var description = uiText.Search.TemplateDescription( template.Id );

            var english = uiText.CanonicalSearch;
            var englishName = string.IsNullOrWhiteSpace( template.Name ) ? english.Boards.UnnamedTemplate : template.Name;
            var shippedName = uiText.Boards.Shipped.GetValueOrDefault( template.Id, "" );
            var englishShipped = english.Boards.Shipped.GetValueOrDefault( template.Id, "" );
            var text = Join( name, template.Id, uiText.Search.TemplateCaption, englishName, english.Search.TemplateCaption,
                shippedName, englishShipped, uiText.Boards.GalleryKeywords, english.Boards.GalleryKeywords );

            yield return new SearchResult( ConfiguratorSections.Boards, SearchKind.Template, name, description, template.Id, text );
        }
    }

    private static IEnumerable<SearchResult> CommandItems( AppConfig config, ConfiguratorText text )
    {
        var drags = text.Keybindings.Drags;
        var english = text.CanonicalSearch.Drags;
        yield return new( ConfiguratorSections.Keybindings, SearchKind.Action, drags.SuggestKeys, drags.SuggestHelp, DragKeybindingNames.Suggest,
            Join( drags.SuggestKeys, drags.SuggestHelp, drags.SuggestKeywords, english.SuggestKeys, english.SuggestHelp, english.SuggestKeywords ) );

        foreach ( var command in CommandSpecifications.All.Where( command => command.Bindable ) )
        {
            yield return CommandItem( config, command, text.Commands.Entries[command.Id], text.Search, text.CanonicalSearch.Search );
        }
    }

    private static SearchResult CommandItem(
        AppConfig config, CommandSpecification command, CommandCaption caption, SettingsSearchText text, SettingsSearchText canonical )
    {
        var current = config.Keybindings.TryGetValue( command.Id, out var custom ) ? custom : command.DefaultBindings;
        var chords = text.Chords( current );
        var defaults = text.Chords( command.DefaultBindings );
        var description = text.CommandDescription( caption.Category, chords );
        if ( chords != defaults )
        {
            description = text.ChangedCommandDescription( caption.Category, chords, defaults );
        }

        // The English index keeps its established matches and order; translated aliases add the selected catalogue's search vocabulary.
        var keywords = caption.Keywords == command.Keywords ? "" : caption.Keywords;

        return new SearchResult( ConfiguratorSections.Keybindings, SearchKind.Command, caption.Label, description, command.Id.Value,
            Join( caption.Label, caption.Category, caption.Description, keywords, command.Label, command.Category, command.Description,
                command.Id.Value, chords, defaults, command.InvariantAliases, canonical.Chords( current ), canonical.Chords( command.DefaultBindings ) ) )
        {
            EnglishLabel = command.Label
        };
    }

    private static string Join( params string[] parts ) => string.Join( '\n', parts );

    /// <summary>Ranks selected or canonical English label matches first, then keywords, keeping the index order otherwise.</summary>
    private static ImmutableArray<SearchResult> Ranked( IEnumerable<SearchResult> results, ImmutableArray<string> words ) =>
        [.. results
            .OrderByDescending( result => Matches( result.Label, words ) || Matches( result.EnglishLabel, words ) )
            .ThenByDescending( result => Matches( result.Keywords, words ) )
            .ThenBy( result => result.Kind == SearchKind.Group )];

    /// <summary>The result with its canonical English label, which a command result already carries.</summary>
    private static SearchResult WithEnglishLabel( SearchResult result, SettingsSearchMetadata canonical ) =>
        result.EnglishLabel.Length > 0 ? result : result with { EnglishLabel = EnglishLabel( result, canonical ) };

    private static string EnglishLabel( SearchResult result, SettingsSearchMetadata canonical )
    {
        if ( result.Kind == SearchKind.Section )
        {
            return canonical.Section( result.Section ).Title;
        }

        if ( result.Section == ConfiguratorSections.Diagnostics && result.Kind == SearchKind.Setting )
        {
            return SettingsSearchMetadata.Diagnostic( canonical.Diagnostics, result.Key ).Title;
        }

        if ( result.Kind == SearchKind.Setting )
        {
            return canonical.Setting( result.Section, result.Key ).Label;
        }

        if ( result.Kind is SearchKind.Action or SearchKind.LibraryAction )
        {
            return result.Section switch
            {
                ConfiguratorSections.Presets => canonical.Presets.AddBuiltInPalette,
                SettingNames.Session => canonical.SavedSessions.ClearTools,
                _ => canonical.Drags.SuggestKeys
            };
        }

        if ( result.Kind == SearchKind.Command )
        {
            return CommandSpecifications.ById[new( result.Key )].Label;
        }

        return "";
    }

    private static void MarkOccurrences( string text, string word, bool[] marked )
    {
        foreach ( var at in WordStarts( text, word ) )
        {
            Array.Fill( marked, true, at, word.Length );
        }
    }

    /// <summary>Where <paramref name="word"/> occurs at the start of a word of <paramref name="text"/>, ignoring case.</summary>
    private static IEnumerable<int> WordStarts( string text, string word )
    {
        var from = 0;
        while ( from < text.Length )
        {
            var at = text.IndexOf( word, from, StringComparison.OrdinalIgnoreCase );
            if ( at < 0 )
            {
                yield break;
            }

            if ( StartsWord( text, word, at ) )
            {
                yield return at;
            }

            from = at + 1;
        }
    }

    /// <summary>
    /// A word starts the text, follows a character that is not a letter or digit, or is a camel-case hump in a key such as
    /// defaultThickness. A query word that itself begins with punctuation, such as +k, may match anywhere.
    /// </summary>
    private static bool StartsWord( string text, string word, int at ) =>
        at == 0 ||
        CjkSearch.IsWordStart( text, at ) ||
        !char.IsLetterOrDigit( word[0] ) ||
        !char.IsLetterOrDigit( text[at - 1] ) ||
        (char.IsLower( text[at - 1] ) && char.IsUpper( text[at] ));

    private static ImmutableArray<(int Start, int Length)> Runs( bool[] marked )
    {
        var runs = ImmutableArray.CreateBuilder<(int Start, int Length)>( );
        var start = -1;
        for ( var index = 0; index <= marked.Length; index++ )
        {
            var on = index < marked.Length && marked[index];
            if ( on && start < 0 )
            {
                start = index;
            }
            else if ( !on && start >= 0 )
            {
                runs.Add( (start, index - start) );
                start = -1;
            }
        }

        return runs.ToImmutable( );
    }
}

/// <summary>The keys of the Boards page's own settings, as the catalog and the page's rows name them.</summary>
internal static class BoardKeys
{
    internal const string AutoCreate = "autoCreate";

    internal const string MaxCount = "maxCount";

    internal const string PanEnabled = "panEnabled";

    internal const string PeekDelayMs = "peekDelayMs";

    internal const string ShowPanBadge = "showPanBadge";

    internal const string Start = "start";

    /// <summary>The keys in page and search order: the start board, then the rest of the card.</summary>
    internal static ImmutableArray<string> All { get; } = [Start, MaxCount, PeekDelayMs, AutoCreate, PanEnabled, ShowPanBadge];
}
