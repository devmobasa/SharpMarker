using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// Shortcuts changed from the command palette: a key pressed for a command, the command's keys taken away, or its default keys back. A
/// key another command has is refused with its name; nothing is ever taken from one command to give to another. Each change is saved to
/// the configuration and takes effect at once.
/// </summary>
internal sealed partial class InteractionRuntime
{
    /// <summary>The key groups the catalogue was built with, kept for rebuilding it after a change.</summary>
    private readonly IEnumerable<CommandChordGroup>? _chordGroups;

    /// <summary>
    /// The shortcuts the catalogue marks <see cref="CommandSpecification.Forwarded"/> run without dismissing the forwarding panel first;
    /// refused font shortcuts keep its interaction too.
    /// </summary>
    internal Outcome? HandleForwardedShortcut( KeyEvent key )
    {
        var owners = Commands.Owners( key );
        if ( Held.IsGuardedRepeat( key ) )
        {
            return Outcome.Consumed;
        }

        if ( key.Repeat && !owners.Any( command => command.Specification.Repeatable ) )
        {
            return null;
        }

        if ( owners.Any( command => command.Specification.Forwarded ) )
        {
            return GuardForwarded( key, Shortcut( key ) );
        }

        var matches = Commands.Matches( key );
        if ( matches.Any( command => command.CanRun( Context( command, key.Mods, null ) )
                .Available ) )
        {
            return null;
        }

        var guarded = matches.FirstOrDefault( command => Styles.RequiresTextStyleAdmission( command.Name, null ) );

        return guarded is null ? null : GuardForwarded( key, Execute( guarded.Name, mods: key.Mods, fromKey: true ) );
    }

    /// <summary>Guards the key of a forwarded shortcut that ran, unless a command of the key may repeat.</summary>
    private Outcome GuardForwarded( KeyEvent key, Outcome result )
    {
        if ( !key.Repeat &&
             result.Handled &&
             !Commands
                 .Owners( key )
                 .Any( command => command.Specification.Repeatable ) )
        {
            Held.Guard( key );
        }

        return result;
    }

    /// <summary>A key pressed as the binding text the configuration keeps, or null when it cannot be a shortcut.</summary>
    internal static string? ShortcutText( KeyCode key, Modifiers mods )
    {
        var token = key switch
        {
            >= KeyCode.A and <= KeyCode.Z => key.ToString( ),
            >= KeyCode.Digit0 and <= KeyCode.Digit9 => (( char ) key).ToString( ),
            KeyCode.None or KeyCode.Home or KeyCode.End => null,
            _ when Enum.IsDefined( key ) => key.ToString( ),
            _ => null
        };

        if ( token is null )
        {
            return null;
        }

        var text = (mods.HasFlag( Modifiers.Ctrl ) ? "Ctrl+" : "") +
                   (mods.HasFlag( Modifiers.Shift ) ? "Shift+" : "") +
                   (mods.HasFlag( Modifiers.Alt ) ? "Alt+" : "") +
                   token;

        // Only text that reads back as the same key is kept: a key the binding syntax cannot name exactly, as one with Super, is no shortcut.
        return KeyChordParser.TryParse( text, out var parsed, out _ ) && parsed.Chord == new KeyChord( key, mods ) ? text : null;
    }

    /// <summary>Why a key cannot become a command's shortcut, or null when it can.</summary>
    internal string? ShortcutRefusal( CommandDef command, KeyCode key, Modifiers mods )
    {
        if ( KeyChord.IsCanvasEscape( key ) )
        {
            return UiText.RuntimeNotices.EscapeClosesPanelsAndCannotBeAShortcut;
        }

        if ( ShortcutText( key, mods ) is not { } text || !KeyChordParser.TryParse( text, out var parsed, out _ ) )
        {
            return UiText.RuntimeNotices.ThatKeyCannotBeAShortcut;
        }

        if ( Commands
            .Bindings( command.Id )
            .Any( binding => binding.Chord == parsed.Chord ) )
        {
            return UiText.RuntimeNotices.AlreadyItsShortcut( parsed.Display );
        }

        return Owner( Commands, parsed.Chord, command ) is { } owner ? UiText.RuntimeNotices.AlreadyRuns( parsed.Display, owner.Label ) : null;
    }

    /// <summary>Gives a command this key in place of its keys; the caller has had the key accepted.</summary>
    internal Outcome SetShortcut( CommandDef command, KeyCode key, Modifiers mods ) => ChangeKeys( command, [ShortcutText( key, mods )!] );

    /// <summary>Gives a command one more key beside its own; the caller has had the key accepted.</summary>
    internal Outcome AddShortcut( CommandDef command, KeyCode key, Modifiers mods ) =>
        ChangeKeys( command, [.. OwnKeys( command ), ShortcutText( key, mods )!], preserveOtherKeys: true );

    /// <summary>Puts a key where one of the command's keys was and keeps the others; the caller has had the key accepted.</summary>
    internal Outcome ReplaceShortcut( CommandDef command, KeyChord old, KeyCode key, Modifiers mods )
    {
        var text = ShortcutText( key, mods )!;
        var own = OwnKeys( command );

        return ChangeKeys( command, [.. own.Select( binding => ChordOf( binding ) == old ? text : binding )], preserveOtherKeys: true );
    }

    /// <summary>Takes one of a command's keys away and keeps the others.</summary>
    internal Outcome RemoveShortcut( CommandDef command, KeyChord chord )
    {
        var own = OwnKeys( command );

        return ChangeKeys( command, [.. own.Where( binding => ChordOf( binding ) != chord )], preserveOtherKeys: true );
    }

    /// <summary>Gives a command these keys as its own and says what it runs on now and what it ran on before, so no key goes unseen.</summary>
    private Outcome ChangeKeys( CommandDef command, ImmutableArray<string> keys, bool preserveOtherKeys = false )
    {
        var before = Commands.Bindings( command.Id );
        var after = string.Join( KeySeparator, keys.Select( key => KeyChordParser.TryParse( key, out var parsed, out _ ) ? parsed.Display : key ) );
        var notice = keys.IsEmpty ? UiText.RuntimeNotices.HasNoShortcutNow( command.Label ) : UiText.RuntimeNotices.NowRunsOn( command.Label, after );

        return ChangeShortcuts( command, State.Config.Keybindings.SetItem( command.Id, keys ), [
                .. State.Config.KeybindingOrder.Remove( command.Id ),
                command.Id
            ], notice + Was( before, keys.Select( ChordOf ), keys.IsEmpty ), preserveOtherKeys );
    }

    /// <summary>The keys a change took, named after its notice; nothing when the command had none or still has the same.</summary>
    private string Was( ImmutableArray<ParsedChord> before, IEnumerable<KeyChord?> after, bool removed )
    {
        var chords = before
            .Select( chord => ( KeyChord? ) chord.Chord )
            .ToHashSet( );
        if ( before.IsEmpty || chords.SetEquals( after ) )
        {
            return "";
        }

        return UiText.RuntimeNotices.PreviousShortcut( Shown( before ), removed );
    }

    /// <summary>
    /// A command's keys as the file spells them, in the order they show: its configured spelling, or, for a key a group gives it, the
    /// spelling the file keeps. Configured keys another command holds are left out, as clearing leaves them out.
    /// </summary>
    private ImmutableArray<string> OwnKeys( CommandDef command )
    {
        var configured = State.Config.Keybindings.TryGetValue( command.Id, out var custom ) ? custom : command.Specification.DefaultBindings;

        return
        [
            .. Commands
                .Bindings( command.Id )
                .Select( held => configured.FirstOrDefault( text => ChordOf( text ) == held.Chord ) ?? held.CanonicalText ?? held.Display )
        ];
    }

    private static KeyChord? ChordOf( string text ) => KeyChordParser.TryParse( text, out var parsed, out _ ) ? parsed.Chord : null;

    private static string Shown( ImmutableArray<ParsedChord> keys ) => string.Join( KeySeparator, keys.Select( key => key.Display ) );

    private const string KeySeparator = " / ";

    /// <summary>
    /// Takes a command's keys away; it still runs from the palette, menus and toolbar. Keys the configuration gives it that another command
    /// holds go too, so they do not come back to it once that command lets them go.
    /// </summary>
    internal Outcome ClearShortcut( CommandDef command )
    {
        var configured = State.Config.Keybindings.TryGetValue( command.Id, out var custom ) ? custom : command.Specification.DefaultBindings;
        if ( Commands.Bindings( command.Id )
                 .IsEmpty &&
             configured.All( string.IsNullOrWhiteSpace ) )
        {
            State.Notices.Tell( UiText.RuntimeNotices.HasNoShortcut( command.Label ) );

            return Outcome.Consumed;
        }

        return ChangeShortcuts( command, State.Config.Keybindings.SetItem( command.Id, [] ), [
                .. State.Config.KeybindingOrder.Remove( command.Id ),
                command.Id
            ], UiText.RuntimeNotices.ShortcutClearedWithPrevious( command.Label, Was( Commands.Bindings( command.Id ), [], removed: true ) ) );
    }

    /// <summary>
    /// Gives a command its default keys back, unless the configuration it would make gives one of them to another command: one that has it
    /// now, or one the configuration gives it to as well, which would take it once this command's own keys are gone. A command with no keys
    /// of its own whose default another command holds is told so, not that it has its default.
    /// </summary>
    internal Outcome ResetShortcut( CommandDef command )
    {
        var overridden = State.Config.Keybindings.ContainsKey( command.Id );
        var keybindings = State.Config.Keybindings.Remove( command.Id );
        var order = State.Config.KeybindingOrder.Remove( command.Id );
        var proposed = !overridden ? Commands :
            new CommandCatalog( State.Config with { Keybindings = keybindings, KeybindingOrder = order }, UiText.Commands, UiText.Drag, _chordGroups );
        foreach ( var binding in command.Specification.DefaultBindings )
        {
            if ( KeyChordParser.TryParse( binding, out var parsed, out _ ) &&
                 !proposed
                     .Bindings( command.Id )
                     .Any( held => held.Chord == parsed.Chord ) )
            {
                var owner = Owner( proposed, parsed.Chord, command );
                State.Notices.Tell( owner is null ? UiText.RuntimeNotices.NotResetCannotBeItsShortcut( parsed.Display ) :
                    Owner( Commands, parsed.Chord, command ) is null ? UiText.RuntimeNotices.NotResetConfigurationAlsoGives( parsed.Display, owner.Label ) :
                    UiText.RuntimeNotices.NotResetRunsNow( parsed.Display, owner.Label ) );

                return Outcome.Consumed;
            }
        }

        if ( !overridden )
        {
            State.Notices.Tell( UiText.RuntimeNotices.AlreadyHasItsDefaultShortcut( command.Label ) );

            return Outcome.Consumed;
        }

        var restored = proposed.Bindings( command.Id );
        var keys = restored.IsEmpty ? UiText.RuntimeNotices.NoShortcut : Shown( restored );
        var previous = Was( Commands.Bindings( command.Id ), restored.Select( chord => ( KeyChord? ) chord.Chord ), removed: false );

        return ChangeShortcuts( command, keybindings, order, UiText.RuntimeNotices.ShortcutRestored( command.Label, keys, previous ) );
    }

    /// <summary>The command other than <paramref name="command"/> that a key runs in a catalogue, alone or in a group.</summary>
    private static CommandDef? Owner( CommandCatalog commands, KeyChord chord, CommandDef command ) =>
        commands
            .Matches( new KeyEvent( 0, chord.Key, "", true, false, chord.Modifiers ) )
            .FirstOrDefault( other => other.Id != command.Id );

    /// <summary>
    /// Makes a change and says so. A key the configuration gives another command as well, held from it by this command until now, goes to
    /// it once this command lets the key go; the notice names it, so no command takes a key unseen.
    /// </summary>
    private Outcome ChangeShortcuts( CommandDef command, ImmutableDictionary<CommandId, ImmutableArray<string>> keybindings, ImmutableArray<CommandId> order,
        string notice, bool preserveOtherKeys = false )
    {
        var before = Commands;
        var config = State.Config with { Keybindings = keybindings, KeybindingOrder = order };
        var proposed = new CommandCatalog( config, UiText.Commands, UiText.Drag, _chordGroups );
        var refusal = ShortcutChangeRefusal( command, proposed, preserveOtherKeys );
        if ( refusal is not null )
        {
            State.Notices.Tell( refusal );

            return Outcome.Consumed;
        }

        State.Config = config;
        Commands = proposed;
        var taken = Commands
            .All.Where( other => other.Id != command.Id )
            .SelectMany( other => Commands
                .Bindings( other.Id )
                .Where( chord => !before
                    .Bindings( other.Id )
                    .Any( held => held.Chord == chord.Chord ) )
                .Select( chord => UiText.RuntimeNotices.RunsNow( chord.Display, other.Label ) ) );

        State.Notices.Tell( notice + string.Concat( taken ) );

        return Outcome.With( new SaveConfiguration( State.Config ) { FailureButton = SettingsButton.EditShortcuts } );
    }

    /// <summary>
    /// An explicit override disables default sharing. Refuse a lost owner before changing configuration; an edit to one key also keeps
    /// shadowed keys from moving to another command. Whole-command changes retain their existing, announced handoff of released keys.
    /// </summary>
    private string? ShortcutChangeRefusal( CommandDef command, CommandCatalog proposed, bool preserveOtherKeys )
    {
        foreach ( var other in Commands.All.Where( other => other.Id != command.Id ) )
        {
            var before = Commands.Bindings( other.Id );
            var after = proposed.Bindings( other.Id );
            foreach ( var chord in before )
            {
                if ( !after.Any( held => held.Chord == chord.Chord ) )
                {
                    return UiText.RuntimeNotices.NotChangedWouldBeRemovedFrom( chord.Display, other.Label );
                }
            }

            if ( !preserveOtherKeys )
            {
                continue;
            }

            foreach ( var chord in after )
            {
                if ( !before.Any( held => held.Chord == chord.Chord ) )
                {
                    return UiText.RuntimeNotices.NotChangedWouldBeAddedTo( chord.Display, other.Label );
                }
            }
        }

        return null;
    }
}
