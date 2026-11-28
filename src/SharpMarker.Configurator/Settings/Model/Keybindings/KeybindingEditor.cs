using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// The Keybindings page's model, free of any control: one entry per bindable command with its effective and default chords, what
/// it shares a chord with and what the binding validation says, the page's filters and search, and the edits that turn one
/// configuration into the next. Chords compare in canonical form. An edit never leaves two commands on one chord unseen: it
/// returns a <see cref="PendingConflict"/> that the caller resolves with <see cref="ResolveReplace"/> or
/// <see cref="ResolveSwap"/>.
/// </summary>
internal sealed partial class KeybindingEditor
{
    private readonly Dictionary<CommandId, KeybindingEntry> _byId = [];

    private readonly HashSet<string> _known;

    /// <param name="config">The configuration being edited; the editor never changes it.</param>
    /// <param name="hyprland">The chords Hyprland takes before the overlay; none outside Hyprland.</param>
    internal KeybindingEditor( AppConfig config, HyprlandKeyMap? hyprland = null )
    {
        Config = config;
        Hyprland = hyprland ?? HyprlandKeyMap.Empty;
        _hyprlandKeys = HyprlandKeysByCommand( config );
        var groups = KeybindingConflicts.Find( config );
        _known = [.. groups.Select( group => group.Key )];
        var issues = BindingValidation
            .Diagnose( config, includeCollisions: false )
            .Where( issue => issue.Kind == BindingIssueKind.UnsupportedBinding )
            .ToLookup( issue => issue.Command );

        var entries = ImmutableArray.CreateBuilder<KeybindingEntry>( );
        foreach ( var command in CommandSpecifications.All.Where( command => command.Bindable ) )
        {
            var entry = Entry( config, command, groups, issues[command.Id] );
            _byId[command.Id] = entry;
            entries.Add( entry );
        }

        Rows = entries.ToImmutable( );
    }

    internal AppConfig Config { get; }

    /// <summary>Every bindable command, in the catalogue's order.</summary>
    internal ImmutableArray<KeybindingEntry> Rows { get; }

    internal KeybindingEntry? Find( CommandId id ) => _byId.GetValueOrDefault( id );

    /// <summary>How many commands each filter lists, ignoring the search.</summary>
    internal int Count( KeybindingFilter filter ) => Rows.Count( entry => Passes( entry, filter ) );

    /// <summary>
    /// The commands that pass <paramref name="filter"/>, whose label, category, ID, chords or default chords contain every word of
    /// <paramref name="search"/>, and, when <paramref name="chord"/> is given, that hold exactly that chord.
    /// </summary>
    internal ImmutableArray<KeybindingEntry> Query( KeybindingFilter filter, string search, CommandText text, string? chord = null )
    {
        var words = search.Split( default( char[] ), StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );

        return
        [
            .. Rows
                .Where( entry => Passes( entry, filter ) )
                .Where( entry => words.All( word => MatchesWord( entry, word, text ) ) )
                .Where( entry => chord is null || HoldsChord( entry, chord ) )
        ];
    }

    /// <summary>The commands bound to exactly this chord, for "Find by shortcut".</summary>
    internal ImmutableArray<KeybindingEntry> FindByChord( string chord ) => [.. Rows.Where( entry => HoldsChord( entry, chord ) )];

    private static KeybindingEntry Entry( AppConfig config, CommandSpecification command, ImmutableArray<ConflictGroup> groups,
        IEnumerable<BindingIssue> issues )
    {
        var chords = KeybindingConflicts.Effective( config, command );
        var modified = !ChordText.SameChords( chords, command.DefaultBindings );
        var conflicts = groups
            .Where( group => group.Holders.Contains( command.Id ) )
            .Select( group => new ChordConflict( group.Chord, group.Display, [.. group.Holders.Where( id => id != command.Id )] ) );

        return new KeybindingEntry( command, chords, command.DefaultBindings, config.Keybindings.ContainsKey( command.Id ), modified,
            [.. conflicts], [.. issues] );
    }

    private bool Passes( KeybindingEntry entry, KeybindingFilter filter ) => filter switch
    {
        KeybindingFilter.Modified => entry.Modified,
        KeybindingFilter.Conflicts => entry.HasConflict,
        KeybindingFilter.Unbound => entry.IsUnbound,
        KeybindingFilter.TakenByHyprland => IsTakenByHyprland( entry.Command.Id ),
        _ => true
    };

    /// <summary>
    /// True when the word appears in the command's label, category, ID, chords or default chords, ignoring case, or when the word
    /// is itself a chord, spelled in any order, that the command holds or has by default.
    /// </summary>
    private static bool MatchesWord( KeybindingEntry entry, string word, CommandText text )
    {
        var command = entry.Command;
        var caption = text.Entries[command.Id];
        if ( MatchesSelectedCaption( command, caption, word ) )
        {
            return true;
        }

        if ( Contains( command.Label, word ) || Contains( command.Category, word ) || Contains( command.Id.Value, word ) )
        {
            return true;
        }

        if ( HasChordText( entry, word ) )
        {
            return true;
        }

        var info = ChordText.Parse( word );

        return info.Valid && entry.Chords.Concat( entry.Defaults ).Any( text => ChordText.Parse( text ).Identity == info.Identity );
    }

    private static bool HoldsChord( KeybindingEntry entry, string chord )
    {
        var identity = ChordText.Parse( chord ).Identity;

        return entry.Chords.Any( text => ChordText.Parse( text ).Identity == identity );
    }

    /// <summary>True when a chord of the command, set or default, in the file's spelling or as people read it, contains the word.</summary>
    private static bool HasChordText( KeybindingEntry entry, string word ) => entry
        .Chords.Concat( entry.Defaults )
        .Concat( entry.Displays )
        .Concat( entry.DefaultDisplays )
        .Concat( entry.Labels )
        .Concat( entry.DefaultLabels )
        .Any( text => Contains( text, word ) );

    private static bool Contains( string text, string word ) => text.Contains( word, StringComparison.OrdinalIgnoreCase );

    private static bool MatchesSelectedCaption( CommandSpecification command, CommandCaption caption, string word ) =>
        Contains( caption.Label, word ) || Contains( caption.Category, word ) ||
        HasTranslatedWord( caption.Description, command.Description, word ) || HasCommandKeyword( command, caption, word );

    private static bool HasCommandKeyword( CommandSpecification command, CommandCaption caption, string word )
    {
        if ( Contains( command.InvariantAliases, word ) )
        {
            return true;
        }

        return HasTranslatedWord( caption.Keywords, command.Keywords, word );
    }

    private static bool HasTranslatedWord( string selected, string canonical, string word ) => selected != canonical && Contains( selected, word );
}
