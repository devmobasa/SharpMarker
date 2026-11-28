namespace SharpMarker.Platform.Wayland;

internal enum WaylandShellPreference
{
    Auto,
    LayerShell,
    XdgShell,
    Invalid,
}

internal readonly record struct WaylandSessionEnvironment( WaylandShellPreference ShellPreference, string RequestedShell, bool IsGnomeDesktop )
{
    public static WaylandSessionEnvironment CaptureCurrent( ) => FromValues(
        Environment.GetEnvironmentVariable( LocalNames.WAYSCRIBERWAYLANDSHELL ), Environment.GetEnvironmentVariable( LocalNames.XDGCURRENTDESKTOP ),
        Environment.GetEnvironmentVariable( LocalNames.XDGSESSIONDESKTOP ), Environment.GetEnvironmentVariable( LocalNames.DESKTOPSESSION ),
        Environment.GetEnvironmentVariable( LocalNames.GNOMESHELLSESSIONMODE ) );

    internal static WaylandSessionEnvironment FromValues( string? requestedShell, params string?[] desktopNames )
    {
        var requested = string.IsNullOrWhiteSpace( requestedShell ) ? "auto" : requestedShell.Trim( );
        var preference = requested.ToLowerInvariant( ) switch
        {
            LocalNames.Auto => WaylandShellPreference.Auto,
            LocalNames.Layer or ProtocolNames.LayerShell => WaylandShellPreference.LayerShell,
            LocalNames.Xdg or ProtocolNames.XdgShell => WaylandShellPreference.XdgShell,
            _ => WaylandShellPreference.Invalid,
        };

        var isGnome = desktopNames.Any( static value => !string.IsNullOrWhiteSpace( value ) && value.Contains( "gnome", StringComparison.OrdinalIgnoreCase ) );

        return new WaylandSessionEnvironment( preference, requested, isGnome );
    }
}

file static class LocalNames
{
    internal const string Auto = "auto";

    internal const string DESKTOPSESSION = "DESKTOP_SESSION";

    internal const string GNOMESHELLSESSIONMODE = "GNOME_SHELL_SESSION_MODE";

    internal const string Layer = "layer";

    internal const string WAYSCRIBERWAYLANDSHELL = "WAYSCRIBER_WAYLAND_SHELL";

    internal const string Xdg = "xdg";

    internal const string XDGCURRENTDESKTOP = "XDG_CURRENT_DESKTOP";

    internal const string XDGSESSIONDESKTOP = "XDG_SESSION_DESKTOP";
}
