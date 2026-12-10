namespace SharpMarker.Interaction.Input;

[Flags]
public enum Modifiers : byte
{
    None = 0, Ctrl = 1, Shift = 2, Alt = 4, Super = 8
}

/// <summary>Canonical keysym-derived identities. Letters use lowercase symbols; no evdev numbers are admitted as a fallback.</summary>
public enum KeyCode : uint
{
    None = 0,
    Escape = 0xff1b,
    Tab = 0xff09,
    Enter = 0xff0d,
    Backspace = 0xff08,
    Delete = 0xffff,
    Space = 0x20,
    ArrowLeft = 0xff51,
    ArrowUp = 0xff52,
    ArrowRight = 0xff53,
    ArrowDown = 0xff54,
    Home = 0xff50,
    End = 0xff57,
    PageUp = 0xff55,
    PageDown = 0xff56,
    Menu = 0xff67,
    Equal = 0x3d,
    Minus = 0x2d,
    Comma = 0x2c,
    Period = 0x2e,
    Slash = 0x2f,
    Semicolon = 0x3b,
    Apostrophe = 0x27,
    Grave = 0x60,
    LeftBracket = 0x5b,
    RightBracket = 0x5d,
    Backslash = 0x5c,
    A = 0x61,
    B = 0x62,
    C = 0x63,
    D = 0x64,
    E = 0x65,
    F = 0x66,
    G = 0x67,
    H = 0x68,
    I = 0x69,
    J = 0x6a,
    K = 0x6b,
    L = 0x6c,
    M = 0x6d,
    N = 0x6e,
    O = 0x6f,
    P = 0x70,
    Q = 0x71,
    R = 0x72,
    S = 0x73,
    T = 0x74,
    U = 0x75,
    V = 0x76,
    W = 0x77,
    X = 0x78,
    Y = 0x79,
    Z = 0x7a,
    Digit0 = 0x30,
    Digit1 = 0x31,
    Digit2 = 0x32,
    Digit3 = 0x33,
    Digit4 = 0x34,
    Digit5 = 0x35,
    Digit6 = 0x36,
    Digit7 = 0x37,
    Digit8 = 0x38,
    Digit9 = 0x39,
    F1 = 0xffbe,
    F2 = 0xffbf,
    F3 = 0xffc0,
    F4 = 0xffc1,
    F5 = 0xffc2,
    F6 = 0xffc3,
    F7 = 0xffc4,
    F8 = 0xffc5,
    F9 = 0xffc6,
    F10 = 0xffc7,
    F11 = 0xffc8,
    F12 = 0xffc9,
    F13 = 0xffca,
    F14 = 0xffcb,
    F15 = 0xffcc,
    F16 = 0xffcd,
    F17 = 0xffce,
    F18 = 0xffcf,
    F19 = 0xffd0,
    F20 = 0xffd1,
    F21 = 0xffd2,
    F22 = 0xffd3,
    F23 = 0xffd4,
    F24 = 0xffd5,

    // The side mouse buttons, as shortcut keys. See ReservedKeyCodes: these lie above every keysym XKB can produce.
    MouseBack = ReservedKeyCodes.First,
    MouseForward = ReservedKeyCodes.First + 1,
    MouseExtra1 = ReservedKeyCodes.First + 2,
    MouseExtra2 = ReservedKeyCodes.First + 3,
    MouseExtra3 = ReservedKeyCodes.First + 4,
    MouseExtra4 = ReservedKeyCodes.First + 5,
    StylusPrimary = ReservedKeyCodes.First + 6,
    StylusSecondary = ReservedKeyCodes.First + 7,
}

public readonly record struct KeyChord( KeyCode Key, Modifiers Modifiers )
{
    private const uint ShiftLeftKeysym = 0xffe1;

    private const uint HyperRightKeysym = 0xffee;

    private const uint IsoLevel3ShiftKeysym = 0xfe03;

    private const uint IsoLevel5ShiftKeysym = 0xfe11;

    private const uint ModeSwitchKeysym = 0xff7e;

    internal static bool IsCanvasEscape( KeyCode key ) => key == KeyCode.Escape;

    internal static bool IsModifierKey( KeyCode key ) =>
        ( uint ) key is >= ShiftLeftKeysym and <= HyperRightKeysym or IsoLevel3ShiftKeysym or IsoLevel5ShiftKeysym or ModeSwitchKeysym;

    public bool Matches( KeyEvent input, bool repeatable = false ) =>
        input.Pressed && (!input.Repeat || repeatable) && input.Key == Key && input.Mods == Modifiers;

    /// <summary>Platform supplies the resolved keysym and whether Shift was consumed to produce punctuation.</summary>
    public static KeyChord ResolveKeysym( uint keysym, Modifiers modifiers, bool shiftConsumed = false, uint? unmodifiedKeysym = null )
    {
        if ( ReservedKeyCodes.IsReserved( keysym ) || unmodifiedKeysym is { } unmodified && ReservedKeyCodes.IsReserved( unmodified ) )
        {
            return new( KeyCode.None, modifiers );
        }

        if ( keysym is >= 'A' and <= 'Z' )
        {
            keysym += 'a' - 'A';
        }

        if ( modifiers.HasFlag( Modifiers.Shift ) )
        {
            if ( modifiers.HasFlag( Modifiers.Ctrl ) && unmodifiedKeysym is '+' or '=' or '-' )
            {
                return new( unmodifiedKeysym == '-' ? KeyCode.Minus : KeyCode.Equal, modifiers );
            }

            if ( unmodifiedKeysym is >= '0' and <= '9' )
            {
                return new( ( KeyCode ) unmodifiedKeysym.Value, modifiers );
            }
        }

        // XKB reports Shift as consumed for every key whose type has a shifted level, even when this press types the plain symbol,
        // as F-keys and Backspace do in some keymaps. Shift is dropped only when it changed the symbol, as for ; turning into :.
        if ( keysym is not (>= 'a' and <= 'z') && shiftConsumed && keysym != unmodifiedKeysym )
        {
            modifiers &= ~Modifiers.Shift;
        }

        var key = keysym switch
        {
            0xff8d => KeyCode.Enter,
            0xfe20 => KeyCode.Tab,
            '+' => KeyCode.Equal,
            '_' => KeyCode.Minus,
            _ => ( KeyCode ) keysym
        };

        if ( keysym is '+' or '_' or 0xfe20 )
        {
            modifiers |= Modifiers.Shift;
        }

        return new( key, modifiers );
    }
}

/// <summary>
/// A parsed chord. <paramref name="Display"/> is the text shown to people; <paramref name="CanonicalText"/> is the spelling the file keeps, which
/// differs for the side mouse buttons and is searched beside the label.
/// </summary>
public readonly record struct ParsedChord( KeyChord Chord, string Display, string? CanonicalText = null )
{
    public string SearchText => CanonicalText is null ? Display : Display + " " + CanonicalText;
}

/// <summary>The keys that hold Alt, by the keysyms key events carry as their key; not bindable keys of their own.</summary>
internal static class AltKeys
{
    internal const KeyCode Left = ( KeyCode ) 0xffe9;

    internal const KeyCode Right = ( KeyCode ) 0xffea;
}
