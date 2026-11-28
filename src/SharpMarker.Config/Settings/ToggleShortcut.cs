namespace SharpMarker.Config;

/// <summary>The daemon's GTK accelerator preference; null uses the default. The portal boundary converts it to XDG syntax.</summary>
public static class ToggleShortcut
{
    public const string Section = "daemon";

    public const string Key = "toggleShortcut";

    public const string Path = Section + "." + Key;

    public const string Default = "<Ctrl><Shift>g";

    public const string Id = "toggle-overlay";

    public static string? Normalize( string? value )
    {
        if ( string.IsNullOrWhiteSpace( value ) || !ShortcutTriggerSyntax.TryParse( value, out var prefix, out var key ) )
        {
            return null;
        }

        return GtkPrefix( prefix ) + key;
    }

    public static bool IsValid( string? value ) => string.IsNullOrWhiteSpace( value ) || ShortcutTriggerSyntax.TryParse( value, out _, out _ );

    private static string GtkPrefix( string prefix )
    {
        var modifiers = prefix
            .Split( '+' )
            .ToHashSet( StringComparer.Ordinal );

        var gtk = GtkModifiers
            .Where( modifier => modifiers.Contains( modifier.Xdg ) )
            .Select( modifier => modifier.Gtk );

        return string.Concat( gtk );
    }

    private static readonly (string Xdg, string Gtk)[] GtkModifiers =
    [
        ("CTRL", "<Ctrl>"),
        ("SHIFT", "<Shift>"),
        ("ALT", "<Alt>"),
        ("NUM", "<Mod2>"),
        ("LOGO", "<Super>")
    ];
}
