using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Services.Shortcuts;

/// <summary>
/// Reads a Hyprland bind as the overlay chord it takes. Only Shift, Ctrl and Alt can be part of an overlay chord, so a bind that needs Super,
/// Caps Lock or another lock or level modifier never takes one. Keysym names map to the overlay's keys ignoring case, as Hyprland matches
/// them; a bind on a keycode (<c>code:N</c>) depends on the keyboard layout and is left out, as are scroll directions, switches and the
/// buttons that draw. Side buttons map as the overlay reads evdev codes: Side and Back are Mouse Back, Extra and Forward are Mouse Forward.
/// </summary>
public static class HyprlandChords
{
    private const HyprlandModifiers OverlayModifiers = HyprlandModifiers.Shift | HyprlandModifiers.Ctrl | HyprlandModifiers.Alt;

    /// <summary>The overlay chord <paramref name="bind"/> takes, or false when no overlay chord can match it.</summary>
    public static bool TryChord( HyprlandBind bind, out BindingChord chord )
    {
        chord = default;
        if ( (bind.Modifiers & ~OverlayModifiers) != HyprlandModifiers.None || OverlayKey( bind.Key ) is not { } token )
        {
            return false;
        }

        if ( !KeybindingSyntax.TryParse( token, out var parsed, out _ ) )
        {
            return false;
        }

        chord = new BindingChord( parsed.Chord.Key, parsed.Chord.Modifiers | Modifiers( bind.Modifiers ) );

        return true;
    }

    private static BindingModifiers Modifiers( HyprlandModifiers modifiers )
    {
        var result = BindingModifiers.None;
        if ( modifiers.HasFlag( HyprlandModifiers.Shift ) )
        {
            result |= BindingModifiers.Shift;
        }

        if ( modifiers.HasFlag( HyprlandModifiers.Ctrl ) )
        {
            result |= BindingModifiers.Ctrl;
        }

        if ( modifiers.HasFlag( HyprlandModifiers.Alt ) )
        {
            result |= BindingModifiers.Alt;
        }

        return result;
    }

    /// <summary>The overlay's spelling of a Hyprland key, or null for a key no overlay chord uses.</summary>
    private static string? OverlayKey( string key )
    {
        if ( key.Length == 1 && char.IsAsciiLetterOrDigit( key[0] ) )
        {
            return key;
        }

        if ( key.StartsWith( LocalNames.MousePrefix, StringComparison.Ordinal ) )
        {
            return MouseKey( key[LocalNames.MousePrefix.Length..] );
        }

        if ( IsFunctionKey( key ) )
        {
            return key;
        }

        return NamedKey( key.ToLowerInvariant( ) );
    }

    private static bool IsFunctionKey( string key ) =>
        key.Length > 1 && key[0] is 'F' or 'f' && int.TryParse( key[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var number ) &&
        number is >= 1 and <= LocalNames.LastFunctionKey;

    /// <summary>XKB keysym names, lowercased, that name an overlay key. Most are spelled the same in the overlay's syntax.</summary>
    private static string? NamedKey( string name ) => name switch
    {
        "escape" or "tab" or "return" or "backspace" or "space" or "delete" or "up" or "down" or "left" or "right" or "home" or "end" or
            "menu" or "equal" or "minus" or "comma" or "period" or "slash" or "semicolon" or "apostrophe" or "grave" or "backslash" => name,
        "prior" or "page_up" => LocalNames.PageUp,
        "next" or "page_down" => LocalNames.PageDown,
        "bracketleft" => LocalNames.LeftBracket,
        "bracketright" => LocalNames.RightBracket,
        _ => null
    };

    /// <summary>The overlay's name of the button with evdev code <paramref name="code"/>, or null for one that draws or is not a shortcut.</summary>
    private static string? MouseKey( string code )
    {
        if ( !int.TryParse( code, NumberStyles.None, CultureInfo.InvariantCulture, out var number ) )
        {
            return null;
        }

        return number switch
        {
            EvdevButtons.Side or EvdevButtons.Back => MouseButtonNames.Back,
            EvdevButtons.Extra or EvdevButtons.Forward => MouseButtonNames.Forward,
            EvdevButtons.Task => MouseButtonNames.Extra1,
            EvdevButtons.Extra2 => MouseButtonNames.Extra2,
            EvdevButtons.Extra3 => MouseButtonNames.Extra3,
            EvdevButtons.Extra4 => MouseButtonNames.Extra4,
            _ => null
        };
    }

    /// <summary>The evdev codes of linux/input-event-codes.h that Hyprland writes after <c>mouse:</c>.</summary>
    private static class EvdevButtons
    {
        internal const int Side = 0x113;

        internal const int Extra = 0x114;

        internal const int Forward = 0x115;

        internal const int Back = 0x116;

        internal const int Task = 0x117;

        internal const int Extra2 = 0x118;

        internal const int Extra3 = 0x119;

        internal const int Extra4 = 0x11a;
    }
}

file static class LocalNames
{
    internal const string MousePrefix = "mouse:";

    internal const int LastFunctionKey = 24;

    internal const string PageUp = "pageup";

    internal const string PageDown = "pagedown";

    internal const string LeftBracket = "leftbracket";

    internal const string RightBracket = "rightbracket";
}
