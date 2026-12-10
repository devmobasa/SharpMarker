using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The Settings window's navigation, save bar and keybinding tools, driven through real input where the user would.</summary>
public sealed partial class SettingsWindowTests
{
    private static readonly string[] Captions =
    [
        "Interface", "General", "Toolbar", "Click highlight", "Input HUD", "Passthrough", "Colour profiles", "General", "Tablet and touch",
        "Presets & colours", "Boards",
        "Capture", "PDF export", "Keybindings",
        "Session", "Daemon", "Background", "Performance", "Logging", "Diagnostics", "What's new"
    ];
}
