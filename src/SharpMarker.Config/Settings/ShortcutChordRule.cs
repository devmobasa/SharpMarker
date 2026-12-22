using System.Globalization;
using System.Text;

namespace SharpMarker.Config;

/// <summary>The key a press counts as for shortcuts, as an X keysym, and the modifiers that stay part of its chord.</summary>
public readonly record struct PressedChord( uint Keysym, BindingModifiers Modifiers );

/// <summary>
/// The one rule that turns a key press into the chord that shortcuts are matched by. The overlay gives it what the compositor's keymap
/// resolves and the shortcut recorder of Settings what its window system reports, so a recorded chord is one that the overlay matches.
/// </summary>
public static class ShortcutChordRule
{
    private const uint EnterKeysym = 0xff0d;

    private const uint KeypadEnterKeysym = 0xff8d;

    private const uint TabKeysym = 0xff09;

    /// <summary>What Shift and Tab give together (ISO_Left_Tab).</summary>
    private const uint ShiftedTabKeysym = 0xfe20;

    /// <summary>№, a sign among the Cyrillic letters that Russian layouts type with Shift and 3.</summary>
    private const uint NumeroKeysym = 0x06b0;

    private const uint FirstFunctionKeysym = 0xffbe;

    /// <summary>F24, the last function key that a binding can name.</summary>
    private const uint LastFunctionKeysym = 0xffd5;

    /// <summary>Added to a code point to give the keysym of a character that has no older keysym of its own.</summary>
    private const uint UnicodeKeysyms = 0x01000000;

    private const uint LastUnicodeKeysym = 0x0110ffff;

    /// <summary>The first letter of Greek, the first block after the Latin letters, their marks and the phonetic letters.</summary>
    private const uint FirstOtherScript = 0x370;

    private const uint FirstLatinExtendedAdditional = 0x1e00;

    private const uint LastLatinExtendedAdditional = 0x1eff;

    /// <summary>
    /// The chord of a key that gave <paramref name="keysym"/> with <paramref name="modifiers"/> held. A chord names the character that the
    /// press typed, and Shift stays in it only where it did not go into that character: Shift+/ on a US layout is a question mark. Digits
    /// and the size keys + and - are the exceptions, because they carry shortcuts with Shift on every layout.
    /// </summary>
    /// <param name="shiftConsumed">The layout reports that Shift takes part in choosing this key's symbol.</param>
    /// <param name="unshifted">What the key gives alone, or null when that is not known.</param>
    public static PressedChord Resolve( uint keysym, BindingModifiers modifiers, bool shiftConsumed, uint? unshifted )
    {
        if ( keysym is >= 'A' and <= 'Z' )
        {
            keysym += 'a' - 'A';
        }

        if ( modifiers.HasFlag( BindingModifiers.Shift ) && KeyShiftBelongsTo( keysym, modifiers, unshifted ) is { } key )
        {
            return new( key, modifiers );
        }

        // XKB reports Shift as consumed for every key whose type has a shifted level, even when this press types the plain symbol,
        // as F-keys and Backspace do in some keymaps. Shift is dropped only when it changed the symbol, as for ; turning into :.
        if ( keysym is not (>= 'a' and <= 'z') && shiftConsumed && keysym != unshifted )
        {
            modifiers &= ~BindingModifiers.Shift;
        }

        if ( keysym is '+' or '_' or ShiftedTabKeysym )
        {
            modifiers |= BindingModifiers.Shift;
        }

        return new( Named( keysym ), modifiers );
    }

    /// <summary>The digit or size key that a press with Shift names together with its Shift, or null for every other key.</summary>
    private static uint? KeyShiftBelongsTo( uint keysym, BindingModifiers modifiers, uint? unshifted )
    {
        if ( modifiers.HasFlag( BindingModifiers.Ctrl ) && unshifted is '+' or '=' or '-' )
        {
            return Named( unshifted.Value );
        }

        if ( unshifted is >= '0' and <= '9' )
        {
            return unshifted;
        }

        // On AZERTY the digits are typed with Shift. Alone that is a plain digit, but with Ctrl or Alt the Shift has to stay, or
        // Ctrl+Shift+1 would run what Ctrl+1 runs.
        return IsShiftedDigitChord( keysym, modifiers ) ? keysym : null;
    }

    private static bool IsShiftedDigitChord( uint keysym, BindingModifiers modifiers ) =>
        keysym is >= '0' and <= '9' && (modifiers & (BindingModifiers.Ctrl | BindingModifiers.Alt)) != BindingModifiers.None;

    /// <summary>The key that a keysym with a second name counts as: + is the = key, _ the - key, and the keypad's Enter is Enter.</summary>
    private static uint Named( uint keysym ) => keysym switch
    {
        KeypadEnterKeysym => EnterKeysym,
        ShiftedTabKeysym => TabKeysym,
        '+' => '=',
        '_' => '-',
        _ => keysym
    };

    /// <summary>
    /// The key of <paramref name="keysym"/> as <see cref="KeybindingSyntax"/> reads it, or null for a key that no binding can name, such as
    /// a dead key, an accented letter or a keypad key.
    /// </summary>
    public static string? NameOf( uint keysym )
    {
        if ( keysym is >= FirstFunctionKeysym and <= LastFunctionKeysym )
        {
            return $"F{keysym - FirstFunctionKeysym + 1}";
        }

        if ( keysym is > ' ' and <= '~' )
        {
            var character = (( char ) keysym).ToString( );

            return KeybindingSyntax.TryParse( character, out _, out _ ) ? character : null;
        }

        return SpecialKeyName( keysym );
    }

    private static string? SpecialKeyName( uint keysym ) => keysym switch
    {
        ' ' => "Space",
        0xff08 => "Backspace",
        TabKeysym => "Tab",
        EnterKeysym => "Enter",
        0xff1b => "Escape",
        0xff50 => "Home",
        0xff51 => "Left",
        0xff52 => "Up",
        0xff53 => "Right",
        0xff54 => "Down",
        0xff55 => "PageUp",
        0xff56 => "PageDown",
        0xff57 => "End",
        0xff67 => "Menu",
        0xffff => "Delete",
        _ => null
    };

    /// <summary>
    /// Whether a press belongs to a script without Latin letters, so that for shortcuts its key counts as what it gives on a Latin layout.
    /// With Shift the key alone decides too, because a Hebrew layout types capital Latin letters with Shift.
    /// </summary>
    public static bool TypesOtherScript( uint keysym, uint unshifted, BindingModifiers modifiers ) =>
        IsOtherScript( keysym ) || modifiers.HasFlag( BindingModifiers.Shift ) && IsOtherScript( unshifted );

    /// <summary>
    /// Whether a key that gives <paramref name="keysym"/> types a script without Latin letters, such as Cyrillic, Greek or Hebrew. No
    /// shortcut can name such a character. Accented Latin letters are not among them: é on a French layout is a key of its own.
    /// </summary>
    private static bool IsOtherScript( uint keysym )
    {
        if ( keysym is >= UnicodeKeysyms and <= LastUnicodeKeysym )
        {
            return IsOtherScriptCharacter( keysym - UnicodeKeysyms );
        }

        return IsOlderKeysymOfOtherScript( keysym );
    }

    private static bool IsOtherScriptCharacter( uint character )
    {
        if ( character is < FirstOtherScript or >= FirstLatinExtendedAdditional and <= LastLatinExtendedAdditional ||
             !Rune.TryCreate( character, out var rune ) )
        {
            return false;
        }

        return Rune.IsLetterOrDigit( rune ) || Rune.GetUnicodeCategory( rune ) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;
    }

    /// <summary>X gave these scripts a block of 256 keysyms each before it took over Unicode.</summary>
    private static bool IsOlderKeysymOfOtherScript( uint keysym ) => (keysym >> 8) switch
    {
        0x04 => true, // Katakana
        0x05 => true, // Arabic
        0x06 => keysym != NumeroKeysym, // Cyrillic
        0x07 => true, // Greek
        0x0c => true, // Hebrew
        0x0d => true, // Thai
        0x0e => true, // Hangul
        _ => false
    };
}
