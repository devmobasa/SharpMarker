using System.Text;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;

namespace SharpMarker.Interaction.Presentation;

internal sealed partial class InputHud
{
    private readonly record struct ChipIdentity(
        KeyCode? Key, MouseButton? Button, ScrollAxis? Axis, Modifiers Mods, bool Positive = false, string? Symbol = null );

    private static ChipIdentity Identity( InputEvent input ) => input switch
    {
        KeyEvent key => KeyIdentity( key ),
        PointerButton button => new( null, button.Button, null, button.Mods ),
        Scrolled scroll => new( null, null, scroll.Axis, scroll.Mods, scroll.Steps > 0 ),
        _ => throw new ArgumentException( "Only displayed input has a chip identity.", nameof( input ) )
    };

    private static ChipIdentity KeyIdentity( KeyEvent key )
    {
        var canonical = CanonicalKey( key.Key );
        var mods = IsBareModifierKey( canonical ) ? Modifiers.None : key.Mods;
        var symbol = key.Key == KeyCode.None ? key.Symbol : null;

        return new( canonical, null, null, mods, Symbol: symbol );
    }

    private static bool IsBareModifierKey( KeyCode key ) => ( uint ) key is
        InputHudKeyCodes.ShiftLeft or InputHudKeyCodes.ControlLeft or InputHudKeyCodes.AltLeft or InputHudKeyCodes.SuperLeft;

    /// <summary>The physical aliases that share a keycap keep combining, independently of the keycap's displayed words.</summary>
    private static KeyCode CanonicalKey( KeyCode key ) => ( uint ) key switch
    {
        InputHudKeyCodes.ShiftRight => ( KeyCode ) InputHudKeyCodes.ShiftLeft,
        InputHudKeyCodes.ControlRight => ( KeyCode ) InputHudKeyCodes.ControlLeft,
        InputHudKeyCodes.AltRight => ( KeyCode ) InputHudKeyCodes.AltLeft,
        InputHudKeyCodes.SuperRight => ( KeyCode ) InputHudKeyCodes.SuperLeft,
        InputHudKeyCodes.InsertKeypad => ( KeyCode ) InputHudKeyCodes.Insert,
        InputHudKeyCodes.HomeKeypad => KeyCode.Home,
        InputHudKeyCodes.LeftKeypad => KeyCode.ArrowLeft,
        InputHudKeyCodes.UpKeypad => KeyCode.ArrowUp,
        InputHudKeyCodes.RightKeypad => KeyCode.ArrowRight,
        InputHudKeyCodes.DownKeypad => KeyCode.ArrowDown,
        InputHudKeyCodes.PageUpKeypad => KeyCode.PageUp,
        InputHudKeyCodes.PageDownKeypad => KeyCode.PageDown,
        InputHudKeyCodes.EndKeypad => KeyCode.End,
        InputHudKeyCodes.DeleteKeypad => KeyCode.Delete,
        _ => CharacterIdentity( key )
    };

    private static KeyCode CharacterIdentity( KeyCode key )
    {
        var scalar = ( uint ) key;
        if ( scalar is >= '!' and <= '~' or >= '\u00a1' and <= '\u00ff' )
        {
            return UnicodeKey( new Rune( ( int ) scalar ) );
        }

        if ( scalar > InputHudKeyCodes.UnicodeBase && scalar <= InputHudKeyCodes.UnicodeMaximum &&
             Rune.TryCreate( ( int ) (scalar - InputHudKeyCodes.UnicodeBase), out var rune ) && !Rune.IsControl( rune ) )
        {
            return UnicodeKey( rune );
        }

        return key;
    }

    private static KeyCode UnicodeKey( Rune rune ) => ( KeyCode ) (InputHudKeyCodes.UnicodeBase + ( uint ) Rune.ToUpperInvariant( rune ).Value);
}
