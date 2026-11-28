using System.Text;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Presentation;

/// <summary>
/// The input HUD's chips: the keys, chords, mouse buttons and wheel turns the overlay receives, oldest first, each fading out once the
/// configured time has passed since it was last pressed. A press of the newest chip's key again counts on that chip instead of adding one,
/// and a held key keeps its chip. Text typed into a text field is not shown: the HUD shows what a viewer would need to repeat a command, not
/// what is being written.
/// </summary>
internal sealed partial class InputHud( InteractionClock clock )
{
    /// <summary>How often a fading chip repaints.</summary>
    private const int FrameMs = 16;

    private readonly List<Chip> _chips = [];

    private bool _on;

    /// <summary>When a fading chip repaints next; it stays put until a tick reaches it, so the owner loop can wait for it.</summary>
    private long? _frame;

    /// <summary>Whether the HUD shows; turning it off clears its chips.</summary>
    internal bool On
    {
        get => _on;
        set
        {
            _on = value;
            Clear( );
        }
    }

    /// <summary>Changes whenever a chip is added, counts again, or goes, so what lays the chips out knows when to again.</summary>
    internal int Version { get; private set; }

    /// <summary>Whether any chip is left to show; the HUD costs nothing while there is none.</summary>
    internal bool Showing => _chips.Count > 0;

    /// <summary>Forgets the chips, as when the overlay hides: the next showing starts with none.</summary>
    internal void Clear( )
    {
        _chips.Clear( );
        _frame = null;
        Version++;
    }

    /// <summary>
    /// Records what an input shows, if anything, and returns whether the chips changed. <paramref name="typing"/>: a text field takes the
    /// keys that type text.
    /// </summary>
    internal bool Observe( InputEvent input, bool typing, InputHudConfig config, HudText text )
    {
        if ( !_on || Label( input, typing, config.ShowMouse, config.ShowBareModifiers, text ) is not { } label )
        {
            return false;
        }

        var now = clock.Timestamp;
        var steps = input is Scrolled scroll ? WheelSteps( scroll ) : 0;
        var repeat = input is KeyEvent { Repeat: true } or Scrolled;
        var identity = Identity( input );
        if ( _chips.Count > 0 &&
             _chips[^1] is { } newest &&
             newest.Identity == identity &&
             (config.CombineRepeats || repeat) &&
             Age( newest, now ) < config.DisplayMs )
        {
            newest.Count++;
            newest.Steps += steps;
            newest.Last = now;
            newest.Still = config.FadeMs == 0;
        }
        else
        {
            // A held key whose chip faded or was pushed aside by another starts a chip again.
            _chips.Add( new( identity, label, now ) { Steps = steps, Scroll = input is Scrolled } );
        }

        Version++;
        Trim( config );

        return true;
    }

    /// <summary>Drops the oldest chips beyond the configured most, as after a reload lowers it.</summary>
    internal void Trim( InputHudConfig config )
    {
        if ( _chips.Count > config.MaxEntries )
        {
            _chips.RemoveRange( 0, _chips.Count - config.MaxEntries );
            Version++;
        }
    }

    /// <summary>Drops the chips that have faded out, and times the next frame while one fades.</summary>
    internal void Tick( InputHudConfig config )
    {
        if ( _chips.Count == 0 )
        {
            _frame = null;

            return;
        }

        var now = clock.Timestamp;
        var fading = false;
        for ( var index = _chips.Count - 1; index >= 0; index-- )
        {
            _chips[index].Still |= config.FadeMs == 0;
            var age = Age( _chips[index], now );
            if ( age >= config.DisplayMs + config.FadeMs )
            {
                _chips.RemoveAt( index );
                Version++;
            }
            else
            {
                fading |= !_chips[index].Still && age >= config.DisplayMs;
            }
        }

        if ( !fading )
        {
            _frame = null;
        }
        else if ( _frame is not { } frame || now >= frame )
        {
            _frame = clock.After( TimeSpan.FromMilliseconds( FrameMs ) );
        }
    }

    /// <summary>Whether a chip is past its display time, so it fades or leaves with the frame's time rather than with a change of the chips.</summary>
    internal bool IsFading( InputHudConfig config )
    {
        var now = clock.Timestamp;
        foreach ( var chip in _chips )
        {
            if ( Age( chip, now ) > config.DisplayMs )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The chips still showing, oldest first, each with its label and opacity.</summary>
    internal IEnumerable<ChipVisual> Shown( InputHudConfig config, HudText text )
    {
        var now = clock.Timestamp;
        foreach ( var chip in _chips )
        {
            chip.Still |= config.FadeMs == 0;
            var age = Age( chip, now );
            if ( age < config.DisplayMs + config.FadeMs )
            {
                var count = chip.Scroll ? Math.Max( 1, ( int ) MathF.Round( chip.Steps ) ) : chip.Count;

                var label = ShownLabel( chip, text );

                yield return new( count > 1 ? text.Repeat( label, count ) : label,
                    chip.Still || age <= config.DisplayMs ? 1 : 1 - ( float ) ((age - config.DisplayMs) / config.FadeMs) )
                { FontSize = config.FontSize };
            }
        }
    }

    /// <summary>
    /// When the chips next change, as an absolute time that holds until a tick reaches it: the next frame of a fade, else when the first
    /// chip starts fading, by the display time configured now. A chip already fading or gone before a tick has timed its frames asks for
    /// one at once.
    /// </summary>
    internal long? NextDeadline( InputHudConfig config )
    {
        if ( _chips.Count == 0 )
        {
            return _frame;
        }

        var now = clock.Timestamp;
        var next = _frame;
        foreach ( var chip in _chips )
        {
            chip.Still |= config.FadeMs == 0;
            var display = chip.Still ? config.DisplayMs + config.FadeMs : config.DisplayMs;
            var fades = clock.After( chip.Last, TimeSpan.FromMilliseconds( display ) );
            var due = fades > now ? fades : _frame ?? now;
            if ( next is not { } earlier || due < earlier )
            {
                next = due;
            }
        }

        return next;
    }

    private double Age( Chip chip, long now ) => clock.Elapsed( chip.Last, now ).TotalMilliseconds;

    /// <summary>
    /// The wheel steps an event turns, fractions kept, so a notch reads once however the compositor splits it; touchpad and other smooth
    /// scrolling turns none and reads once, however many events it arrives in.
    /// </summary>
    private static float WheelSteps( Scrolled scroll ) => scroll.Source is ScrollSource.Wheel or ScrollSource.WheelTilt ? MathF.Abs( scroll.Steps ) : 0;

    /// <summary>A chip's text, as bindings read: modifiers in Ctrl, Shift, Alt, Super order, then the key or the button.</summary>
    private static string? Label( InputEvent input, bool typing, bool mouse, bool bareModifiers, HudText text ) => input switch
    {
        KeyEvent { Pressed: true } key when BareModifier( key.Key ) is { } modifier => bareModifiers ? modifier : null,
        KeyEvent { Pressed: true } key when KeyName( key ) is { } name && !(typing && Types( key )) => Prefix( key.Mods ) + name,
        PointerButton { Pressed: true } button when mouse => Prefix( button.Mods ) + text.Buttons.GetValueOrDefault( button.Button,
            text.Buttons[MouseButton.Extra4] ),

        // Positive steps scroll up or right.
        Scrolled scroll when mouse && scroll.Steps != 0 => Prefix( scroll.Mods ) + text.Scroll( ScrollDirection( scroll.Axis, scroll.Steps > 0 ) ),
        _ => null
    };

    private static string ShownLabel( Chip chip, HudText text )
    {
        if ( ReferenceEquals( chip.Text, text ) )
        {
            return chip.ShownLabel;
        }

        chip.ShownLabel = FormatLabel( chip, text );
        chip.Text = text;

        return chip.ShownLabel;
    }

    private static string FormatLabel( Chip chip, HudText text )
    {
        var identity = chip.Identity;
        if ( identity.Button is { } button )
        {
            return Prefix( identity.Mods ) + text.Buttons.GetValueOrDefault( button, text.Buttons[MouseButton.Extra4] );
        }

        if ( identity.Axis is { } axis )
        {
            return Prefix( identity.Mods ) + text.Scroll( ScrollDirection( axis, identity.Positive ) );
        }

        return chip.Label;
    }

    private static string ScrollDirection( ScrollAxis axis, bool positive ) => (axis, positive) switch
    {
        (ScrollAxis.Vertical, true ) => "↑",
        (ScrollAxis.Vertical, false ) => "↓",
        (_, true ) => "→",
        _ => "←"
    };

    /// <summary>Both physical sides of a modifier share one label, without repeating its held prefix.</summary>
    private static string? BareModifier( KeyCode key ) => ( uint ) key switch
    {
        InputHudKeyCodes.ShiftLeft or InputHudKeyCodes.ShiftRight => "Shift",
        InputHudKeyCodes.ControlLeft or InputHudKeyCodes.ControlRight => "Ctrl",
        InputHudKeyCodes.AltLeft or InputHudKeyCodes.AltRight => "Alt",
        InputHudKeyCodes.SuperLeft or InputHudKeyCodes.SuperRight => "Super",
        _ => null
    };

    /// <summary>A key that types its text into the field that has the keys: no modifier but Shift, and a character to type.</summary>
    private static bool Types( KeyEvent key ) => (key.Mods & ~Modifiers.Shift) == Modifiers.None && key.Text.Length > 0 && !key.Text.Any( char.IsControl );

    private static string Prefix( Modifiers mods ) => (mods.HasFlag( Modifiers.Ctrl ) ? "Ctrl+" : "") +
                                                      (mods.HasFlag( Modifiers.Shift ) ? "Shift+" : "") +
                                                      (mods.HasFlag( Modifiers.Alt ) ? "Alt+" : "") +
                                                      (mods.HasFlag( Modifiers.Super ) ? "Super+" : "");

    /// <summary>
    /// A key's name as bindings print it, with arrows as glyphs, from its keysym rather than the text it types, so a chord that types nothing
    /// still shows. A bare modifier or a lock shows nothing: a modifier appears with the key it is held for.
    /// </summary>
    private static string? KeyName( KeyEvent key ) => key.Key switch
    {
        KeyCode.Escape => "Esc",
        KeyCode.Enter => "Enter",
        KeyCode.Tab => "Tab",
        KeyCode.Backspace => "Backspace",
        KeyCode.Delete => "Delete",
        KeyCode.Space => "Space",
        KeyCode.ArrowLeft => "←",
        KeyCode.ArrowUp => "↑",
        KeyCode.ArrowRight => "→",
        KeyCode.ArrowDown => "↓",
        KeyCode.Home => "Home",
        KeyCode.End => "End",
        KeyCode.PageUp => "PageUp",
        KeyCode.PageDown => "PageDown",
        KeyCode.Menu => "Menu",
        >= KeyCode.F1 and <= KeyCode.F24 => "F" + (key.Key - KeyCode.F1 + 1),
        _ => KeysymName( ( uint ) key.Key ) ?? key.Symbol
    };

    /// <summary>Keys outside the bindings' names: the keypad, a few named keys, and printable symbols by their character.</summary>
    private static string? KeysymName( uint symbol ) => symbol switch
    {
        0xff63 or 0xff9e => "Insert",
        0xff61 => "Print",
        0xff13 => "Pause",
        0xff95 => "Home",
        0xff96 => "←",
        0xff97 => "↑",
        0xff98 => "→",
        0xff99 => "↓",
        0xff9a => "PageUp",
        0xff9b => "PageDown",
        0xff9c => "End",
        0xff9d => "Begin",
        0xff9f => "Delete",
        >= 0xffb0 and <= 0xffb9 => "Num " + (symbol - 0xffb0),
        0xffaa => "Num *",
        0xffab => "Num +",
        0xffad => "Num -",
        0xffae => "Num .",
        0xffaf => "Num /",

        // Printable Latin-1 keysyms are their characters; others carry their Unicode code point above InputHudKeyCodes.UnicodeBase.
        >= 0x21 and <= 0x7e or >= 0xa1 and <= 0xff => (( char ) symbol)
            .ToString( )
            .ToUpperInvariant( ),
        > InputHudKeyCodes.UnicodeBase and <= InputHudKeyCodes.UnicodeMaximum => UnicodeKeysymName( symbol ),
        _ => null
    };

    private static string? UnicodeKeysymName( uint symbol )
    {
        if ( !Rune.TryCreate( ( int ) (symbol - InputHudKeyCodes.UnicodeBase), out var rune ) || Rune.IsControl( rune ) )
        {
            return null;
        }

        return rune
            .ToString( )
            .ToUpperInvariant( );
    }

    private sealed class Chip( ChipIdentity identity, string label, long last )
    {
        internal ChipIdentity Identity { get; } = identity;

        internal string Label { get; } = label;

        internal HudText? Text { get; set; }

        internal string ShownLabel { get; set; } = label;

        /// <summary>The presses this chip counts.</summary>
        internal int Count { get; set; } = 1;

        /// <summary>A scroll chip counts wheel steps rather than events.</summary>
        internal bool Scroll { get; init; }

        /// <summary>The wheel steps a scroll chip counts, fractions kept.</summary>
        internal float Steps { get; set; }

        internal long Last { get; set; } = last;

        /// <summary>A snapped chip stays opaque until it goes, even if motion returns before then.</summary>
        internal bool Still { get; set; }
    }
}
