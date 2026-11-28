using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>Which commands the Keybindings page lists.</summary>
internal enum KeybindingFilter
{
    All,
    Modified,
    Conflicts,
    Unbound,

    /// <summary>Commands with a shortcut that a Hyprland bind, other than one that runs Wayscriber, takes before the overlay sees it.</summary>
    TakenByHyprland
}

/// <summary>A chord as written in the file, with its canonical identity when the binding syntax accepts it.</summary>
internal readonly record struct ChordInfo( string Text, bool Valid, BindingChord Chord, string Display )
{
    /// <summary>Equal for chords that name the same key press, such as <c>ctrl+k</c> and <c>Ctrl+K</c>.</summary>
    internal string Identity => Valid ? CanonicalIdentity( ) : ChordNames.Unparsed + Text.Trim( ).ToUpperInvariant( );

    private string CanonicalIdentity( ) => Chord.Key + ChordNames.KeySeparator + (( int ) Chord.Modifiers).ToString( CultureInfo.InvariantCulture );
}

/// <summary>Reads chords the way the overlay does, so the editor and the overlay agree on which chords are equal.</summary>
internal static class ChordText
{
    internal static ChordInfo Parse( string text )
    {
        if ( KeybindingSyntax.TryParse( text, out var parsed, out _ ) )
        {
            return new ChordInfo( text, true, parsed.Chord, parsed.Display );
        }

        return new ChordInfo( text, false, default, text.Trim( ) );
    }

    /// <summary>True when both lists hold the same chords, whatever their order or spelling.</summary>
    internal static bool SameChords( IEnumerable<string> first, IEnumerable<string> second )
    {
        var left = first
            .Select( text => Parse( text ).Identity )
            .ToHashSet( );

        return left.SetEquals( second.Select( text => Parse( text ).Identity ) );
    }
}

/// <summary>A chord that several commands hold; <paramref name="Others"/> are the commands besides the one asking.</summary>
internal sealed record ChordConflict( BindingChord Chord, string Display, ImmutableArray<CommandId> Others )
{
    /// <summary>The chord as people read it.</summary>
    internal string Label => MouseButtonNames.ToLabel( Display );
}

/// <summary>One bindable command as the Keybindings page shows it.</summary>
internal sealed record KeybindingEntry(
    CommandSpecification Command,
    ImmutableArray<string> Chords,
    ImmutableArray<string> Defaults,
    bool Explicit,
    bool Modified,
    ImmutableArray<ChordConflict> Conflicts,
    ImmutableArray<BindingIssue> Issues )
{
    internal bool HasConflict => !Conflicts.IsDefaultOrEmpty;

    internal bool IsUnbound => Chords.IsDefaultOrEmpty;

    /// <summary>Each effective chord in its canonical display form.</summary>
    internal ImmutableArray<string> Displays => [.. Chords.Select( text => ChordText.Parse( text ).Display )];

    internal ImmutableArray<string> DefaultDisplays => [.. Defaults.Select( text => ChordText.Parse( text ).Display )];

    /// <summary>Each effective chord as people read it, such as "Ctrl+Mouse Back"; the canonical <see cref="Displays"/> are what the file keeps.</summary>
    internal ImmutableArray<string> Labels => [.. Displays.Select( MouseButtonNames.ToLabel )];

    internal ImmutableArray<string> DefaultLabels => [.. DefaultDisplays.Select( MouseButtonNames.ToLabel )];
}

/// <summary>
/// A chord that would end up on two commands. The caller shows it and resolves it with <see cref="KeybindingEditor.ResolveReplace"/>,
/// <see cref="KeybindingEditor.ResolveSwap"/> or by cancelling, which leaves the configuration alone.
/// </summary>
internal sealed record PendingConflict(
    CommandId Command,
    ImmutableArray<CommandId> Touched,
    ImmutableArray<ChordConflict> Conflicts,
    AppConfig Proposed,
    int? Index,
    string? OldChord )
{
    /// <summary>The first conflicting chord, as the panel names it.</summary>
    internal string Display => Conflicts[0].Display;

    internal string Label => Conflicts[0].Label;

    /// <summary>Swap applies to re-recording one chord that exactly one other command holds, and leaves no conflict behind.</summary>
    internal bool CanSwap => Index is not null && OldChord is not null && Conflicts is [{ Others.Length: 1 }] && SwapIsClean;

    /// <summary>False when giving the other command the old chord would itself collide; the editor decides when it builds the conflict.</summary>
    internal bool SwapIsClean { get; init; } = true;
}

/// <summary>The outcome of an edit: the new configuration, or a pending conflict with the configuration left as it was.</summary>
internal sealed record KeybindingEdit( AppConfig Config, PendingConflict? Pending )
{
    internal bool IsPending => Pending is not null;
}

file static class ChordNames
{
    internal const string KeySeparator = "|";

    internal const string Unparsed = "?";
}
