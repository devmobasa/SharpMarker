namespace SharpMarker.Config;

/// <summary>Value-taking palette commands also available to the normal command dispatcher.</summary>
public static class PaletteCommandNames
{
    private const string IdPrefix = "palette.";

    public static string Id( string name ) => IdPrefix + name.Replace( '_', '-' );

    public const string Board = "palette_board";

    public const string Stamp = "palette_stamp";

    public const string Colour = "palette_colour";

    public const string TextWeight = "palette_text_weight";

    public const string Font = "palette_font";

    public const string Template = "palette_template";

    public const string Session = "palette_session";

    public const string Page = "palette_page";

    public const string Preset = "palette_preset";

    public const string Profile = "palette_profile";

    public const string Theme = "palette_theme";

    public const string Layout = "palette_layout";

    public const string ZoomPosition = "palette_zoom_position";

    public const string StatusPosition = "palette_status_position";

    public const string HudPosition = "palette_hud_position";

    public const string LandingStyle = "palette_landing_style";

    public const string Motion = "toggle_reduced_motion";

    public const string Landing = "toggle_palette_landing";

    public const string MultiMonitor = "toggle_multi_monitor";

    public const string UseSeveralMonitors = "toggle_several_monitors";

    public const string PagePerMonitor = "toggle_page_per_monitor";

    public const string Notices = "toggle_palette_notices";
}
