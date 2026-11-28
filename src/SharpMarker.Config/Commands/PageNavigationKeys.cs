using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>
/// Wayscriber's page keys; PageUp and PageDown nudge a selection instead, as there. GNOME and Ubuntu take Ctrl+Alt+arrows for
/// workspaces, so their sessions get Ctrl+arrows and Ctrl+PageUp/PageDown instead, as Wayscriber chooses from the same variables.
/// </summary>
public static class PageNavigationKeys
{
    // Declared first: the session's choice below reads it while the type initializes.
    private static readonly string[] DesktopVariables = ["XDG_CURRENT_DESKTOP", "XDG_SESSION_DESKTOP", "DESKTOP_SESSION"];

    /// <summary>Whether a session's desktop names, any of which may be missing, call for Ctrl+arrows.</summary>
    public static bool PrefersControlArrows( IEnumerable<string?> desktops ) => desktops.Any( IsGnomeOrUbuntu );

    public static ImmutableArray<string> Previous( bool controlArrows ) =>
        controlArrows ? ["Ctrl+Left", "Ctrl+PageUp"] : ["Ctrl+Alt+Left", "Ctrl+Alt+PageUp"];

    public static ImmutableArray<string> Next( bool controlArrows ) =>
        controlArrows ? ["Ctrl+Right", "Ctrl+PageDown"] : ["Ctrl+Alt+Right", "Ctrl+Alt+PageDown"];

    /// <summary>This session's choice, read once from the desktop variables.</summary>
    public static bool CurrentPrefersControlArrows { get; } = PrefersControlArrows( DesktopVariables.Select( Environment.GetEnvironmentVariable ) );

    public static ImmutableArray<string> CurrentPrevious => Previous( CurrentPrefersControlArrows );

    public static ImmutableArray<string> CurrentNext => Next( CurrentPrefersControlArrows );

    private static bool IsGnomeOrUbuntu( string? desktop ) =>
        desktop is not null &&
        (desktop.Contains( Gnome, StringComparison.OrdinalIgnoreCase ) || desktop.Contains( Ubuntu, StringComparison.OrdinalIgnoreCase ));

    private const string Gnome = "gnome";

    private const string Ubuntu = "ubuntu";
}
