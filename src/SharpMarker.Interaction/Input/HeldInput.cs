using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Input;

/// <summary>
/// What is held down and where the pointer is, from every input whichever surface took it: each key with the surface that owns its press
/// and the shortcut it guards, each source of a reserved key, Tab and Space, and the pointer's place and whether it has left the overlay.
/// Only the router is asked, for the surface that owns a key.
/// </summary>
internal sealed class HeldInput( InputRouter router )
{
    private readonly Dictionary<KeyCode, (KeyboardOwner Owner, long Sequence, KeyChord? GuardedShortcut,
        (Modifiers Original, Modifiers Effective)? Shortcut)> _keys = [];

    private readonly HashSet<(KeyCode Key, long? Tool)> _shortcuts = [];

    private long _sequence;

    private (KeyCode Key, long Timestamp)? _lastPress;

    /// <summary>The fresh key press before the latest one, and when it came.</summary>
    internal (KeyCode Key, long Timestamp)? PreviousPress { get; private set; }

    internal Point2 Pointer { get; private set; }

    /// <summary>
    /// The pointer left the overlay, as when a finger lifts with no mouse on it or the pointer device goes; <see cref="Pointer"/> is only where
    /// it was.
    /// </summary>
    internal bool PointerAway { get; private set; }

    internal bool Tab { get; private set; }

    /// <summary>Space is down, wherever its press went; with it held, a press on a board moves the board.</summary>
    internal bool Space { get; private set; }

    /// <summary>Whether an Alt key is held down now, from every key press and release, whichever surface took them.</summary>
    internal bool Alt => _keys.ContainsKey( AltKeys.Left ) || _keys.ContainsKey( AltKeys.Right );

    /// <summary>Whether a key is down now, from every key press and release, whichever surface took them.</summary>
    internal bool KeyHeld( KeyCode key ) => _keys.ContainsKey( key );

    internal bool ShortcutHeld( KeyCode key, long? tool )
    {
        if ( ReservedKeyCodes.IsReserved( key ) )
        {
            return _shortcuts.Contains( (key, tool) );
        }

        return KeyHeld( key );
    }

    /// <summary>
    /// Follows a key: false for a repeat of a key whose press another surface owns now, or for the release of a reserved key another source
    /// still holds, which commands must not see. A fresh press or a repeat gives the hold's <paramref name="sequence"/>.
    /// </summary>
    internal bool Track( KeyEvent key, out long? sequence )
    {
        sequence = null;
        if ( !TrackShortcut( key ) )
        {
            return false;
        }

        if ( !key.Pressed )
        {
            _keys.Remove( key.Key );
        }
        else if ( key.Repeat )
        {
            if ( !_keys.TryGetValue( key.Key, out var held ) || held.Owner != router.ResolveKeyOwner( key ) )
            {
                return false;
            }

            sequence = held.Sequence;
        }
        else
        {
            var held = (router.ResolveKeyOwner( key ), ++_sequence, ( KeyChord? ) null, ( (Modifiers, Modifiers)? ) null);
            _keys[key.Key] = held;
            sequence = held.Item2;

            PreviousPress = _lastPress;
            _lastPress = (key.Key, key.Timestamp);
        }

        return true;
    }

    /// <summary>Only the last source's release reaches commands that wait on the aggregate reserved key.</summary>
    private bool TrackShortcut( KeyEvent key )
    {
        if ( !ReservedKeyCodes.IsReserved( key.Key ) )
        {
            return true;
        }

        if ( key.Pressed )
        {
            _shortcuts.Add( (key.Key, key.StylusTool) );

            return true;
        }

        _shortcuts.Remove( (key.Key, key.StylusTool) );

        return !_shortcuts.Any( hold => hold.Key == key.Key );
    }

    /// <summary>Follows where the pointer is and whether it has left the overlay, and whether Tab and Space are down.</summary>
    internal void Observe( InputEvent input )
    {
        switch ( input )
        {
            case HeldTabChanged tab:
                Tab = tab.Held;

                break;
            case PointerMoved motion:
                Pointer = motion.Position;
                PointerAway = false;

                break;
            case PointerButton button:
                Pointer = button.Position;
                PointerAway = false;

                break;
            case PointerLeft or FocusChanged { Pointer: true, Gained: false }:
                PointerAway = true;

                break;
            case KeyEvent { Key: KeyCode.Tab } key:
                Tab = key.Pressed;

                break;
            case KeyEvent { Key: KeyCode.Space } key:
                Space = key.Pressed;

                break;
            case KeyHoldCanceled canceled:
                ForgetKey( canceled.Key );

                break;
        }
    }

    /// <summary>A repeat of a key whose press ran a forwarded shortcut that guards it, so the repeat runs nothing.</summary>
    internal bool IsGuardedRepeat( KeyEvent key ) =>
        key.Repeat && _keys.TryGetValue( key.Key, out var held ) && held.GuardedShortcut == new KeyChord( key.Key, key.Mods );

    internal Outcome GuardForwardedShortcut( KeyEvent key, Outcome result, CommandCatalog commands )
    {
        if ( !key.Repeat &&
             result.Handled &&
             !commands
                 .Owners( key )
                 .Any( command => command.Specification.Repeatable ) )
        {
            Guard( key );
        }

        return result;
    }

    /// <summary>A repeat cannot acquire a different shortcut meaning when a shape drag starts or ends during its hold.</summary>
    internal bool TryKeepShortcut( KeyEvent resolved, Modifiers original )
    {
        if ( !_keys.TryGetValue( resolved.Key, out var held ) )
        {
            return false;
        }

        if ( resolved.Repeat )
        {
            if ( held.Shortcut is not { } pressed )
            {
                return false;
            }

            if ( pressed.Original == original )
            {
                return pressed.Effective == resolved.Mods;
            }
        }

        // A deliberate modifier change chooses a new meaning; a drag boundary alone never does.
        held.Shortcut = (original, resolved.Mods);
        _keys[resolved.Key] = held;

        return true;
    }

    /// <summary>The held key's press ran a forwarded shortcut, which its repeats must not run again.</summary>
    private void Guard( KeyEvent key )
    {
        if ( _keys.TryGetValue( key.Key, out var held ) )
        {
            held.GuardedShortcut = new( key.Key, key.Mods );
            _keys[key.Key] = held;
        }
    }

    /// <summary>A keyboard chord was invalidated while its key was held.</summary>
    private void ForgetKey( KeyCode key )
    {
        _keys.Remove( key );
        switch ( key )
        {
            case KeyCode.Tab:
                Tab = false;

                break;
            case KeyCode.Space:
                Space = false;

                break;
        }
    }

    /// <summary>
    /// Forgets keys held down, as when the keyboard leaves: their releases may never arrive, as while passthrough drops the keys, and a
    /// held Tab or Space would otherwise stay latched.
    /// </summary>
    internal void Forget( )
    {
        _keys.Clear( );
        _shortcuts.Clear( );
        Tab = false;
        Space = false;
    }

    /// <summary>
    /// Forgets the mouse side buttons held when the pointer leaves or the mouse goes away: their releases go to wherever the pointer went, so a
    /// held command, as a peek, would otherwise stay latched. It ends as a lost keyboard focus ends it, neither a tap nor a choice assumed.
    /// Keyboard keys and stylus barrels are still held.
    /// </summary>
    internal void ForgetMouseShortcuts( )
    {
        _shortcuts.RemoveWhere( hold => MouseShortcuts.IsMouseKey( hold.Key ) );
        foreach ( var key in _keys.Keys.Where( MouseShortcuts.IsMouseKey ).ToArray( ) )
        {
            _keys.Remove( key );
        }
    }

    /// <summary>A stylus tool went out of range: the barrel buttons it held are no longer held.</summary>
    internal void ForgetStylusTool( long tool )
    {
        _shortcuts.RemoveWhere( hold => TemporaryEraser.IsDepartingTool( hold.Key, hold.Tool, tool ) );
        foreach ( var key in new[] { KeyCode.StylusPrimary, KeyCode.StylusSecondary } )
        {
            if ( !_shortcuts.Any( hold => hold.Key == key ) )
            {
                _keys.Remove( key );
            }
        }
    }
}
