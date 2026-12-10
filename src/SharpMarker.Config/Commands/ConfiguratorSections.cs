namespace SharpMarker.Config;

/// <summary>The Settings section names accepted at the companion launch boundary.</summary>
public static class ConfiguratorSections
{
    public const string Keybindings = TokenNames.Keybindings;

    public const string Boards = SettingNames.Boards;

    public const string Session = SettingNames.Session;

    public const string Presets = "presets";

    public const string Overlay = TokenNames.Overlay;

    public const string Toolbar = "toolbar";

    public const string Daemon = "daemon";

    public const string OnboardingHints = "onboardingHints";

    public const string InputHud = "inputHud";

    public const string ClickHighlight = "clickHighlight";

    /// <summary>The switch that heads a feature's section, such as the input HUD's.</summary>
    public const string Enabled = "enabled";

    public const string Background = "background";

    /// <summary>Settings › System › Diagnostics, which shows the <c>--doctor</c> report.</summary>
    public const string Diagnostics = "diagnostics";

    public const string WhatsNew = "whats-new";

    public static bool IsValid( string section ) => section != SettingNames.SchemaVersion &&
                                                  (section is Background or Presets or Diagnostics or WhatsNew ||
                                                   ConfigJson.Default.AppConfig.Properties.Any( property => property.Name == section ));
}
