namespace SharpMarker.Config;

/// <summary>The curated GTK/XKB key names supported by the toggle preference, without a display, native library or keymap.</summary>
internal static class ShortcutKeysyms
{
    internal static string? CanonicalName( string key )
    {
        if ( key.Length == 1 && char.IsAsciiLetterOrDigit( key[0] ) )
        {
            return key.ToLowerInvariant( );
        }

        foreach ( var name in Names )
        {
            if ( string.Equals( key, name, StringComparison.OrdinalIgnoreCase ) )
            {
                return name;
            }
        }

        return null;
    }

    // These GDK names have the same meaning in GTK3, GTK4 and XKB. Keep this set deliberately closed:
    // vendor and other keysym names can collide even when they round-trip through XKB alone.
    private static readonly string[] Names =
    [
        "F1",
        "F2",
        "F3",
        "F4",
        "F5",
        "F6",
        "F7",
        "F8",
        "F9",
        "F10",
        "F11",
        "F12",
        "F13",
        "F14",
        "F15",
        "F16",
        "F17",
        "F18",
        "F19",
        "F20",
        "F21",
        "F22",
        "F23",
        "F24",
        "F25",
        "F26",
        "F27",
        "F28",
        "F29",
        "F30",
        "F31",
        "F32",
        "F33",
        "F34",
        "F35",
        "space",
        "Return",
        "Tab",
        "Escape",
        "BackSpace",
        "Delete",
        "Insert",
        "Home",
        "End",
        "Page_Up",
        "Page_Down",
        "Up",
        "Down",
        "Left",
        "Right",
        "Print",
        "Pause",
        "plus",
        "minus",
        "equal",
        "comma",
        "period",
        "slash",
        "backslash",
        "semicolon",
        "apostrophe",
        "grave",
        "bracketleft",
        "bracketright"
    ];
}
