using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>
/// Selected text for the Keybindings controls, their feedback and Hyprland binds, with one instance for each language. A property whose name
/// ends in <c>Format</c> is a pattern that only the methods of this class fill in.
/// </summary>
public sealed partial class KeybindingsText
{
    public required DragShortcutText Drags { get; init; }

    public required string ListSeparator { get; init; }

    public required string Title { get; init; }

    public required string UnsupportedTitle { get; init; }

    public required string UnsupportedKnown { get; init; }

    public required string UnsupportedUnknown { get; init; }

    public required string Remove { get; init; }

    public required string Search { get; init; }

    public required string SearchPlaceholder { get; init; }

    public required string NoKeyHint { get; init; }

    public required string Find { get; init; }

    public required string ClearFind { get; init; }

    public required string ResetShown { get; init; }

    public required string ResetAll { get; init; }

    public required string Reset { get; init; }

    public required string Cancel { get; init; }

    public required string Apply { get; init; }

    public required string All { get; init; }

    public required string Modified { get; init; }

    public required string Conflicts { get; init; }

    public required string Unbound { get; init; }

    public required string Conflict { get; init; }

    public required string Invalid { get; init; }

    public required string Keep { get; init; }

    public required string KeepTip { get; init; }

    public required string EditAsText { get; init; }

    public required string NoShortcut { get; init; }

    public required string NoDefault { get; init; }

    public required string RecordingPrompt { get; init; }

    public required string Waiting { get; init; }

    public required string ChipTip { get; init; }

    public required string TextLabel { get; init; }

    public required string TextPlaceholder { get; init; }

    public required string Replace { get; init; }

    public required string ReplaceTip { get; init; }

    public required string CancelTip { get; init; }

    public required string Swap { get; init; }

    public required string Show { get; init; }

    public required string NoModified { get; init; }

    public required string NoConflicts { get; init; }

    public required string NoUnbound { get; init; }

    public required string NoBindings { get; init; }

    public required string SuperRefusal { get; init; }

    public required string PrimaryMouseRefusal { get; init; }

    public required string EmptyBinding { get; init; }

    public required string NoTokens { get; init; }

    public required string UnsupportedTitleForFormat { get; init; }

    public required string RemoveItemFormat { get; init; }

    public required string AddShortcutFormat { get; init; }

    public required string ResetShortcutFormat { get; init; }

    public required string EditShortcutsFormat { get; init; }

    public required string KeepShortcutFormat { get; init; }

    public required string CommandIdFormat { get; init; }

    public required string DefaultCaptionFormat { get; init; }

    public required string ResetDefaultFormat { get; init; }

    public required string RecordingNameFormat { get; init; }

    public required string ChipNameFormat { get; init; }

    public required string ShowingChordFormat { get; init; }

    public required string FilterCountFormat { get; init; }

    public required string ShownCountFormat { get; init; }

    public required string GoToFormat { get; init; }

    public required string NoSearchMatchFormat { get; init; }

    public required string NoChordMatchFormat { get; init; }

    public required string SwapTipFormat { get; init; }

    public required string ShowCommandFormat { get; init; }

    public required string ScrollToFormat { get; init; }

    public required string ConflictSentenceFormat { get; init; }

    public required string ListLastFormat { get; init; }

    public required string CannotBindFormat { get; init; }

    public required string ShiftRefusalFormat { get; init; }

    public required string RecorderRefusalFormat { get; init; }

    public required string MultipleKeysFormat { get; init; }

    public required string UnsupportedKeyFormat { get; init; }

    public required string NoKeyFormat { get; init; }

    public required string TextProblemFormat { get; init; }

    public required string UnknownCommandFormat { get; init; }

    public required string UnsupportedBindingFormat { get; init; }

    public required string ExplicitCollisionFormat { get; init; }

    public required string DefaultCollisionFormat { get; init; }

    public required string ResetOneFormat { get; init; }

    public required string ResetManyFormat { get; init; }

    public required string ResetOneTakingFormat { get; init; }

    public required string ResetManyTakingFormat { get; init; }

    public required string HyprlandFilter { get; init; }

    public required string NoneTakenByHyprland { get; init; }

    public required string RefreshHyprland { get; init; }

    public required string RefreshHyprlandTip { get; init; }

    public required string HyprlandUnreadable { get; init; }

    public required string KeepAnyway { get; init; }

    public required string KeepAnywayTip { get; init; }

    public required string HyprlandBadgeFormat { get; init; }

    public required string HyprlandTakenFormat { get; init; }

    public required string HyprlandYoursFormat { get; init; }

    public required string HyprlandRunsFormat { get; init; }

    public required string HyprlandWarningFormat { get; init; }

    public required string HyprlandFindTakenFormat { get; init; }

    public required string HyprlandFindYoursFormat { get; init; }

    public required string ResetAllMenu { get; init; }

    public required string More { get; init; }

    public required string CopyConfigPath { get; init; }

    public required string CopyChangedJson { get; init; }

    public required string CopyLuaBind { get; init; }

    public required string CopyConfBind { get; init; }

    public required string BindNeedsValue { get; init; }

    public required string SuperAdded { get; init; }

    public required string NoChangesFromDefaults { get; init; }

    public required string OneChangeFromDefaultsFormat { get; init; }

    public required string ManyChangesFromDefaultsFormat { get; init; }

    public string UnsupportedTitleFor( string id ) => string.Format( CultureInfo.InvariantCulture, UnsupportedTitleForFormat, id );

    public string RemoveItem( string value ) => string.Format( CultureInfo.InvariantCulture, RemoveItemFormat, value );

    public string AddShortcut( string label ) => string.Format( CultureInfo.InvariantCulture, AddShortcutFormat, label );

    public string ResetShortcut( string label ) => string.Format( CultureInfo.InvariantCulture, ResetShortcutFormat, label );

    public string EditShortcuts( string label ) => string.Format( CultureInfo.InvariantCulture, EditShortcutsFormat, label );

    public string KeepShortcut( string label ) => string.Format( CultureInfo.InvariantCulture, KeepShortcutFormat, label );

    public string CommandId( string id ) => string.Format( CultureInfo.InvariantCulture, CommandIdFormat, id );

    public string DefaultCaption( string chords ) => string.Format( CultureInfo.InvariantCulture, DefaultCaptionFormat, chords );

    public string ResetDefault( string chords ) => string.Format( CultureInfo.InvariantCulture, ResetDefaultFormat, chords );

    public string RecordingName( string label ) => string.Format( CultureInfo.InvariantCulture, RecordingNameFormat, label );

    public string ChipName( string chord, string label ) => string.Format( CultureInfo.InvariantCulture, ChipNameFormat, chord, label );

    public string ShowingChord( string chord ) => string.Format( CultureInfo.InvariantCulture, ShowingChordFormat, chord );

    public string FilterCount( string label, int count ) => string.Format( CultureInfo.InvariantCulture, FilterCountFormat, label, count );

    public string ShownCount( int count ) => string.Format( CultureInfo.InvariantCulture, ShownCountFormat, count );

    public string GoTo( string category ) => string.Format( CultureInfo.InvariantCulture, GoToFormat, category );

    public string NoSearchMatch( string query ) => string.Format( CultureInfo.InvariantCulture, NoSearchMatchFormat, query );

    public string NoChordMatch( string chord ) => string.Format( CultureInfo.InvariantCulture, NoChordMatchFormat, chord );

    public string SwapTip( string label ) => string.Format( CultureInfo.InvariantCulture, SwapTipFormat, label );

    public string ShowCommand( string label ) => string.Format( CultureInfo.InvariantCulture, ShowCommandFormat, label );

    public string ScrollTo( string label ) => string.Format( CultureInfo.InvariantCulture, ScrollToFormat, label );

    public string ConflictSentence( string chord, string names ) => string.Format( CultureInfo.InvariantCulture, ConflictSentenceFormat, chord, names );

    public string ListLast( string first, string last ) => string.Format( CultureInfo.InvariantCulture, ListLastFormat, first, last );

    public string CannotBind( string key ) => string.Format( CultureInfo.InvariantCulture, CannotBindFormat, key );

    public string ShiftRefusal( string token ) => string.Format( CultureInfo.InvariantCulture, ShiftRefusalFormat, token );

    public string RecorderRefusal( string reason ) => string.Format( CultureInfo.InvariantCulture, RecorderRefusalFormat, reason );

    public string MultipleKeys( string input ) => string.Format( CultureInfo.InvariantCulture, MultipleKeysFormat, input );

    public string UnsupportedKey( string token ) => string.Format( CultureInfo.InvariantCulture, UnsupportedKeyFormat, token );

    public string NoKey( string input ) => string.Format( CultureInfo.InvariantCulture, NoKeyFormat, input );

    public string TextProblem( string token, string reason ) => string.Format( CultureInfo.InvariantCulture, TextProblemFormat, token, reason );

    public string UnknownCommand( string id ) => string.Format( CultureInfo.InvariantCulture, UnknownCommandFormat, id );

    public string UnsupportedBinding( string label, string input ) => string.Format( CultureInfo.InvariantCulture, UnsupportedBindingFormat, label, input );

    public string ExplicitCollision( string chord, string label, string winner ) =>
        string.Format( CultureInfo.InvariantCulture, ExplicitCollisionFormat, chord, label, winner );

    public string DefaultCollision( string chord, string label, string winner ) =>
        string.Format( CultureInfo.InvariantCulture, DefaultCollisionFormat, chord, label, winner );

    public string ResetOne( int count ) => string.Format( CultureInfo.InvariantCulture, ResetOneFormat, count );

    public string ResetMany( int count ) => string.Format( CultureInfo.InvariantCulture, ResetManyFormat, count );

    public string ResetOneTaking( int count, string chords ) => string.Format( CultureInfo.InvariantCulture, ResetOneTakingFormat, count, chords );

    public string ResetManyTaking( int count, string chords ) => string.Format( CultureInfo.InvariantCulture, ResetManyTakingFormat, count, chords );

    /// <summary>The badge on a row, naming what the Hyprland bind does.</summary>
    public string HyprlandBadge( string action ) => string.Format( CultureInfo.InvariantCulture, HyprlandBadgeFormat, action );

    /// <summary>A shortcut a Hyprland bind takes first, for the badge's tooltip and accessible name.</summary>
    public string HyprlandTaken( string chord, string action ) => string.Format( CultureInfo.InvariantCulture, HyprlandTakenFormat, chord, action );

    /// <summary>A shortcut a Hyprland bind that runs Wayscriber takes, which is the person's own binding.</summary>
    public string HyprlandYours( string chord, string action ) => string.Format( CultureInfo.InvariantCulture, HyprlandYoursFormat, chord, action );

    /// <summary>The bind's dispatcher and argument as Hyprland runs them.</summary>
    public string HyprlandRuns( string command ) => string.Format( CultureInfo.InvariantCulture, HyprlandRunsFormat, command );

    /// <summary>The warning when a recorded or typed chord is one Hyprland takes first.</summary>
    public string HyprlandWarning( string chord, string action ) => string.Format( CultureInfo.InvariantCulture, HyprlandWarningFormat, chord, action );

    /// <summary>Under "Find by shortcut", what pressing the chord does: a Hyprland bind runs before any overlay command.</summary>
    public string HyprlandFindTaken( string chord ) => string.Format( CultureInfo.InvariantCulture, HyprlandFindTakenFormat, chord );

    public string HyprlandFindYours( string chord ) => string.Format( CultureInfo.InvariantCulture, HyprlandFindYoursFormat, chord );

    public string ChangesFromDefaults( int count )
    {
        if ( count == 0 )
        {
            return NoChangesFromDefaults;
        }

        return string.Format( CultureInfo.InvariantCulture, count == 1 ? OneChangeFromDefaultsFormat : ManyChangesFromDefaultsFormat, count );
    }

    public string Problem( BindingProblem problem ) => problem.Kind switch
    {
        BindingProblemKind.Empty => EmptyBinding,
        BindingProblemKind.NoTokens => NoTokens,
        BindingProblemKind.MultipleKeys => MultipleKeys( problem.Input ),
        BindingProblemKind.PrimaryMouse => PrimaryMouseRefusal,
        BindingProblemKind.UnsupportedKey => UnsupportedKey( problem.Input ),
        BindingProblemKind.NoKey => NoKey( problem.Input ),
        BindingProblemKind.Super => SuperRefusal,
        BindingProblemKind.CannotBind => CannotBind( problem.Input ),
        BindingProblemKind.ShiftedSymbol => ShiftRefusal( problem.Input ),
        _ => throw new ArgumentOutOfRangeException( nameof( problem ) )
    };

    public string Issue( BindingIssue issue, CommandText commands ) => issue.Kind switch
    {
        BindingIssueKind.UnknownCommand => UnknownCommand( issue.Command.Value ),
        BindingIssueKind.UnsupportedBinding => UnsupportedBinding( commands.Entries[issue.Command].Label, issue.Binding ),
        BindingIssueKind.Collision => Collision( issue, commands ),
        _ => throw new ArgumentOutOfRangeException( nameof( issue ) )
    };

    private string Collision( BindingIssue issue, CommandText commands )
    {
        var label = commands.Entries[issue.Command].Label;
        var winner = commands.Entries[issue.Winner!.Value].Label;
        var chord = MouseButtonNames.ToLabel( issue.Binding );
        if ( issue.WinnerExplicit )
        {
            return ExplicitCollision( chord, label, winner );
        }

        return DefaultCollision( chord, label, winner );
    }

    public string ResetQuestion( int count, IEnumerable<string> taken )
    {
        var chords = string.Join( ListSeparator, taken );
        if ( chords.Length > 0 )
        {
            return count == 1 ? ResetOneTaking( count, chords ) : ResetManyTaking( count, chords );
        }

        return count == 1 ? ResetOne( count ) : ResetMany( count );
    }

    public string CommandList( IReadOnlyList<CommandId> ids, CommandText commands )
    {
        var labels = ids.Select( id => commands.Entries[id].Label ).ToArray( );
        if ( labels.Length == 1 )
        {
            return labels[0];
        }

        return ListLast( string.Join( ListSeparator, labels[..^1] ), labels[^1] );
    }
}
