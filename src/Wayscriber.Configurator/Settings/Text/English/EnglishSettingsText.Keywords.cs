using Wayscriber.Config;
using LocalNames = Wayscriber.Configurator.SettingsCatalogNames;

namespace Wayscriber.Configurator;

/// <summary>The words people search for that a setting does not use itself, keyed by configuration path.</summary>
public sealed partial class EnglishSettingsText : SettingsText
{
    private static readonly Dictionary<string, string> Keywords = new( StringComparer.Ordinal )
    {
        [LocalNames.UiTheme] = "dark light night mode appearance",
        [LocalNames.UiReducedMotion] = "animations effects accessibility",
        [LocalNames.OverlayPreferredOutput] = "primary main monitor screen",
        [LocalNames.OverlayOnboardingHints] = "tutorial welcome introduction guide",
        [LocalNames.OverlayControlsDodge] = "overlap avoid away",
        [ToolbarNames.ScaleSetting] = "bigger smaller larger",
        [LocalNames.ToolbarIdleFade] = "inactive transparent opacity",
        [LocalNames.InputHudEnabled] = "keystrokes keycast keyboard",
        [LocalNames.ClickHighlightEnabled] = "ripple mouse cursor",
        [LocalNames.PassthroughScrollPassthrough] = "mouse wheel touchpad scroll_passthrough",
        [LocalNames.DrawingDefaultColor] = "paint brush ink",
        [LocalNames.DrawingDefaultThickness] = "brush line weight",
        [LocalNames.DrawingSmoothingPasses] = "stabilizer stabiliser steady shaky wobble",
        [LocalNames.CaptureScreenshotDirectory] = "location path destination",
        [LocalNames.CaptureFormat] = "jpeg jpg png",
        [LocalNames.CaptureShowRegionLoupe] = "magnifier zoom",
        [LocalNames.SessionRestoreOnStart] = "resume continue previous",
        [LocalNames.SessionCompress] = "zip disk space",
        [LocalNames.DaemonEnabled] = "autostart service login boot",
        [LocalNames.DaemonTray] = "indicator notification area",
        [Wayscriber.Config.ToggleShortcut.Path] = "hotkey global",
        [LocalNames.DaemonUpdateCheck] = "upgrade version",
        [LocalNames.PerformanceUseFrameCallbacks] = "vsync tearing fps",
        [LocalNames.PerformanceEnableAntialiasing] = "jagged aliased",
        [LocalNames.LoggingMinimumLevel] = "verbose trace debug"
    };
}
