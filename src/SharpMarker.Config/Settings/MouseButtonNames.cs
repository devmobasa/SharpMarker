namespace SharpMarker.Config;

/// <summary>
/// The mouse side buttons and stylus barrel buttons a shortcut can use, spelled as the keybinding syntax names them. Each is also a
/// <c>KeyCode</c> member of the same name in Interaction, which reads a parsed binding by that name. A binding is stored in this spelling;
/// <see cref="ParsedBinding.Label"/> gives the reading form shown to people, such as "Ctrl+Mouse Back".
/// </summary>
public static class MouseButtonNames
{
    public const string Back = "MouseBack";

    public const string Forward = "MouseForward";

    public const string Extra1 = "MouseExtra1";

    public const string Extra2 = "MouseExtra2";

    public const string Extra3 = "MouseExtra3";

    public const string Extra4 = "MouseExtra4";

    public const string StylusPrimary = "StylusPrimary";

    public const string StylusSecondary = "StylusSecondary";


    private const char ChordSeparator = '+';

    private static readonly string[] PrimaryNames = ["MouseLeft", "MouseRight", "MouseMiddle", "MousePrimary", "MouseSecondary"];

    private static readonly (string Name, string Label)[] Labels =
    [
        (Back, "Mouse Back"),
        (Forward, "Mouse Forward"),
        (Extra1, "Mouse Extra 1"),
        (Extra2, "Mouse Extra 2"),
        (Extra3, "Mouse Extra 3"),
        (Extra4, "Mouse Extra 4"),
        (StylusPrimary, "Stylus Primary"),
        (StylusSecondary, "Stylus Secondary")
    ];

    /// <summary>The bindable names, in the order the buttons are numbered.</summary>
    public static IReadOnlyList<string> All { get; } = [Back, Forward, Extra1, Extra2, Extra3, Extra4, StylusPrimary, StylusSecondary];

    /// <summary>True for a name of a button that draws or clicks: left, right or middle.</summary>
    public static bool IsPrimary( string token ) => PrimaryNames.Contains( token.Trim( ), StringComparer.OrdinalIgnoreCase );

    /// <summary>True when a binding's key is one of the side buttons, in its canonical spelling.</summary>
    public static bool IsMouseKey( string key ) => All.Contains( key, StringComparer.Ordinal );

    /// <summary>A binding's canonical text as people read it: the modifiers as they are, and a side button as its label.</summary>
    public static string ToLabel( string canonical )
    {
        var split = canonical.LastIndexOf( ChordSeparator );
        var key = canonical[(split + 1)..];
        foreach ( var (name, label) in Labels )
        {
            if ( key == name )
            {
                return canonical[..(split + 1)] + label;
            }
        }

        return canonical;
    }
}
