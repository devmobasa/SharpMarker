namespace SharpMarker.App;

/// <summary>Uses the same compositor identity precedence as desktop diagnostics and active-output lookup.</summary>
internal static class DrawingKeyboardPolicy
{
    internal static bool IsSway( Func<string, string?> environment ) =>
        string.IsNullOrEmpty( environment( "HYPRLAND_INSTANCE_SIGNATURE" ) ) && !string.IsNullOrEmpty( environment( "SWAYSOCK" ) );
}
