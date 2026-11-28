using SharpMarker.Config;

namespace SharpMarker.Services.Shortcuts;

/// <summary>Converts preferences to XDG syntax using the curated GTK/XKB key set shared with preference validation and storage.</summary>
public static class PortalTrigger
{
    public static string? Convert( string value )
    {
        if ( !ShortcutTriggerSyntax.TryParse( value, out var prefix, out var key ) )
        {
            return null;
        }

        return prefix.Length == 0 ? key : prefix + "+" + key;
    }
}
