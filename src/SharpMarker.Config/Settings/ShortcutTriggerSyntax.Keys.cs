namespace SharpMarker.Config;

public static partial class ShortcutTriggerSyntax
{
    private const string ShiftModifier = "SHIFT";

    private const string DigitPrefix = "Digit";

    private static readonly Dictionary<string, string> KeyAliases = new( StringComparer.OrdinalIgnoreCase )
    {
        ["Enter"] = "Return",
        ["Esc"] = "Escape",
        ["Del"] = "Delete",
        ["ArrowUp"] = "Up",
        ["ArrowDown"] = "Down",
        ["ArrowLeft"] = "Left",
        ["ArrowRight"] = "Right",
        ["PageUp"] = "Page_Up",
        ["PageDown"] = "Page_Down",
        ["Prior"] = "Page_Up",
        ["Next"] = "Page_Down",
        ["LeftBracket"] = "bracketleft",
        ["RightBracket"] = "bracketright",
        ["Space"] = "space",
        ["+"] = "plus",
        ["="] = "equal",
        ["-"] = "minus",
        ["_"] = "underscore",
        [","] = "comma",
        ["."] = "period",
        ["/"] = "slash",
        [";"] = "semicolon",
        ["'"] = "apostrophe",
        ["`"] = "grave",
        ["["] = "bracketleft",
        ["]"] = "bracketright",
        ["\\"] = "backslash",
        ["Equal"] = "equal",
        ["Minus"] = "minus",
        ["Comma"] = "comma",
        ["Period"] = "period",
        ["Slash"] = "slash",
        ["Semicolon"] = "semicolon",
        ["Apostrophe"] = "apostrophe",
        ["Grave"] = "grave",
        ["Backslash"] = "backslash"
    };

    private static string? CanonicalKey( string input, string key, List<string> modifiers )
    {
        if ( !input.TrimStart( ).StartsWith( '<' ) && KeybindingSyntax.TryParse( input, out var parsed, out _ ) )
        {
            key = parsed.Chord.Key;
            if ( parsed.Chord.Modifiers.HasFlag( BindingModifiers.Shift ) && !modifiers.Contains( ShiftModifier ) )
            {
                modifiers.Add( ShiftModifier );
            }
        }

        if ( key.StartsWith( DigitPrefix, StringComparison.OrdinalIgnoreCase ) && key.Length == DigitPrefix.Length + 1 && char.IsAsciiDigit( key[^1] ) )
        {
            key = key[^1].ToString( );
        }

        if ( key.Length == 1 && char.IsAsciiLetter( key[0] ) )
        {
            key = key.ToLowerInvariant( );
        }

        return ShortcutKeysyms.CanonicalName( KeyAliases.GetValueOrDefault( key, key ) );
    }
}
