namespace SharpMarker.Config;

/// <summary>Reads GTK accelerators or Wayscriber chords without consulting a desktop or a keyboard layout.</summary>
public static partial class ShortcutTriggerSyntax
{
    private const int MaximumLength = 128;

    // Virtual Meta/Hyper, Mod3/Mod5 and Release have no layout-independent XDG equivalent and are refused.
    private static readonly Dictionary<string, (string Xdg, bool Gtk)> Modifiers = new( StringComparer.OrdinalIgnoreCase )
    {
        ["Ctrl"] = ("CTRL", true),
        ["Ctl"] = ("CTRL", true),
        ["Control"] = ("CTRL", true),
        ["Primary"] = ("CTRL", true),
        ["Shift"] = ("SHIFT", true),
        ["Shft"] = ("SHIFT", true),
        ["Alt"] = ("ALT", true),
        ["Option"] = ("ALT", false),
        ["Mod1"] = ("ALT", true),
        ["Super"] = ("LOGO", true),
        ["Mod4"] = ("LOGO", true),
        ["Logo"] = ("LOGO", false),
        ["Mod2"] = ("NUM", true),
        ["Num"] = ("NUM", false)
    };

    public static bool TryParse( string value, out string prefix, out string key )
    {
        prefix = "";
        key = "";
        if ( string.IsNullOrWhiteSpace( value ) || value.Length > MaximumLength || HasLineBreakOrControl( value ) )
        {
            return false;
        }

        var remaining = value.Trim( );
        var modifiers = new List<string>( );
        if ( remaining.StartsWith( '<' ) )
        {
            while ( remaining.StartsWith( '<' ) )
            {
                var end = remaining.IndexOf( '>' );
                if ( end < 0 || !TryAddModifier( remaining[1..end], modifiers, gtk: true ) )
                {
                    return false;
                }

                remaining = remaining[(end + 1)..];
            }
        }
        else
        {
            while ( remaining.IndexOf( '+' ) is > 0 and var separator )
            {
                if ( !TryAddModifier( remaining[..separator].Trim( ), modifiers ) )
                {
                    return false;
                }

                remaining = remaining[(separator + 1)..].Trim( );
            }
        }

        if ( !IsKeyToken( remaining ) )
        {
            return false;
        }

        var canonical = CanonicalKey( value, remaining, modifiers );
        if ( canonical is null )
        {
            return false;
        }

        key = canonical;
        prefix = string.Join( '+', modifiers );

        return true;
    }

    private static bool HasLineBreakOrControl( string value ) => value.Any( character => char.IsControl( character ) || character is '\u2028' or '\u2029' );

    private static bool TryAddModifier( string name, List<string> modifiers, bool gtk = false )
    {
        if ( !Modifiers.TryGetValue( name, out var modifier ) || gtk && !modifier.Gtk )
        {
            return false;
        }

        if ( !modifiers.Contains( modifier.Xdg ) )
        {
            modifiers.Add( modifier.Xdg );
        }

        return true;
    }

    private static bool IsKeyToken( string key )
    {
        if ( key.Length == 0 || Modifiers.ContainsKey( key ) )
        {
            return false;
        }

        if ( key.Length == 1 && char.IsAscii( key[0] ) && !char.IsWhiteSpace( key[0] ) )
        {
            return true;
        }

        return key.All( character => char.IsAsciiLetterOrDigit( character ) || character == '_' );
    }
}
