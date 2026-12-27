using Wayscriber.Services.Diagnostics;
using Wayscriber.Services.Integration;

namespace Wayscriber.App;

internal sealed partial class InvariantDoctorText : DoctorText
{
    private static readonly Dictionary<DoctorSectionId, string> SectionCaptions = new( )
    {
        [DoctorSectionId.CommandsReceived] = "Commands received",
        [DoctorSectionId.Performance] = "Performance",
        [DoctorSectionId.Build] = "Build",
        [DoctorSectionId.Desktop] = "Desktop",
        [DoctorSectionId.Wayland] = "Wayland protocols",
        [DoctorSectionId.Portals] = "Desktop portals",
        [DoctorSectionId.Tools] = "External tools",
        [DoctorSectionId.Background] = "Background",
        [DoctorSectionId.HyprlandKeys] = "Keys Hyprland takes first",
        [DoctorSectionId.Files] = "Files",
        [DoctorSectionId.Language] = "Language"
    };

    private static readonly Dictionary<DoctorLabel, string> LabelCaptions = new( )
    {
        [DoctorLabel.Version] = "Version",
        [DoctorLabel.FrameNow] = "Now (p95)",
        [DoctorLabel.PerformanceUnavailable] = "Performance diagnostics are unavailable; the daemon may be stopped or older.",
        [DoctorLabel.FrameMean] = "Mean (active seconds, p95)",
        [DoctorLabel.FramePeak] = "Peak (maximum)",
        [DoctorLabel.FrameBudget] = "Refresh-rate budget",
        [DoctorLabel.ProcessReady] = "Process start → ready",
        [DoctorLabel.HideShown] = "Hide → first shown frame",
        [DoctorLabel.FrameActivity] = "Frames are drawn only when something changes.",
        [DoctorLabel.Commit] = "Commit",
        [DoctorLabel.RuntimeIdentifier] = "Platform",
        [DoctorLabel.NativeAot] = "Native AOT",
        [DoctorLabel.Runtime] = "Runtime",
        [DoctorLabel.Executable] = "Executable",
        [DoctorLabel.CurrentDesktop] = "Desktop",
        [DoctorLabel.SessionType] = "Session type",
        [DoctorLabel.WaylandDisplay] = "Wayland display",
        [DoctorLabel.Compositor] = "Compositor",
        [DoctorLabel.Registry] = "Registry",
        [DoctorLabel.PortalService] = "Portal service",
        [DoctorLabel.TrayHost] = "Tray host",
        [DoctorLabel.Daemon] = "Daemon",
        [DoctorLabel.ServiceFile] = "User service",
        [DoctorLabel.ServiceEnabled] = "Service enabled",
        [DoctorLabel.ServiceActive] = "Service active",
        [DoctorLabel.DesktopEntry] = "Desktop entry",
        [DoctorLabel.InterfaceLanguage] = "Interface language",
        [DoctorLabel.LanguageSetting] = "Language setting",
        [DoctorLabel.LanguageOverride] = "WAYSCRIBER_LANGUAGE",
        [DoctorLabel.ToggleShortcut] = "Show or hide overlay shortcut",
        [DoctorLabel.ChineseFont] = "Chinese font",
        [DoctorLabel.Hyprland] = "Hyprland",
        [DoctorLabel.TakenKeys] = "Overlay shortcuts"
    };

    private static readonly Dictionary<DoctorStatus, string> StatusCaptions = new( )
    {
        [DoctorStatus.Ok] = "ok",
        [DoctorStatus.Warning] = "warn",
        [DoctorStatus.Missing] = "missing",
        [DoctorStatus.Info] = "info"
    };

    private static readonly Dictionary<DoctorFeature, string> FeatureCaptions = new( )
    {
        [DoctorFeature.Overlay] = "the overlay",
        [DoctorFeature.OverlayFallback] = "window fallback without layer-shell",
        [DoctorFeature.Buffers] = "drawing frames",
        [DoctorFeature.Monitors] = "monitors",
        [DoctorFeature.MonitorGeometry] = "monitor layout and native export size",
        [DoctorFeature.Input] = "pointer, keyboard and touch",
        [DoctorFeature.Activation] = "focus from other apps",
        [DoctorFeature.CursorShapes] = "cursor shapes",
        [DoctorFeature.InputMethods] = "input methods while typing",
        [DoctorFeature.FractionalScaling] = "sharp fractional scaling",
        [DoctorFeature.FrameTiming] = "frame timing",
        [DoctorFeature.ScreenCapture] = "freeze, zoom, eyedropper and screenshots with drawings",
        [DoctorFeature.TouchpadPinch] = "touchpad pinch zoom",
        [DoctorFeature.ScrollPassthrough] = "scrolling the window below the overlay",
        [DoctorFeature.Tablet] = "pen tablets",
        [DoctorFeature.PortalScreenshots] = "screenshots through the portal",
        [DoctorFeature.ColorPicker] = "picking a screen colour through the portal",
        [DoctorFeature.FileDialogs] = "file dialogs",
        [DoctorFeature.OpenFolders] = "opening folders, files and pages",
        [DoctorFeature.GlobalShortcuts] = "portal shortcuts for showing, hiding and passthrough, including " +
                                          "wayscriber:draw-toggle (tap to switch drawing, hold to draw)",
        [DoctorFeature.CopyTextFromScreen] = "Copy text from screen",
        [DoctorFeature.Clipboard] = "copy and paste",
        [DoctorFeature.ReplayExport] = "Save replay as MP4 or GIF",
        [DoctorFeature.PdfImport] = "Import PDF as board",
        [DoctorFeature.ScreenRecording] = "Record the screen",
        [DoctorFeature.DesktopNotifications] = "desktop notifications"
    };

    private static readonly Dictionary<DoctorPathId, string> PathCaptions = new( )
    {
        [DoctorPathId.Config] = "Configuration",
        [DoctorPathId.Styles] = "Style library",
        [DoctorPathId.Ui] = "Remembered choices",
        [DoctorPathId.Session] = "Session",
        [DoctorPathId.Sessions] = "Recent sessions",
        [DoctorPathId.SessionsFolder] = "Named sessions",
        [DoctorPathId.Onboarding] = "Onboarding",
        [DoctorPathId.StateFolder] = "State and log folder",
        [DoctorPathId.Log] = "Log file",
        [DoctorPathId.UpdateCheck] = "Update check record",
        [DoctorPathId.ServiceUnit] = "User service file",
        [DoctorPathId.DesktopEntry] = "Desktop entry file"
    };

    private static readonly Dictionary<SetupFileState, string> FileCaptions = new( )
    {
        [SetupFileState.UndoPending] = "missing (undo pending)",
        [SetupFileState.NotInstalled] = "not installed",
        [SetupFileState.Unmanaged] = "existing (not managed by setup)",
        [SetupFileState.Installed] = "installed",
        [SetupFileState.Changed] = "changed (backup retained)"
    };

    private static readonly Dictionary<DoctorSizeUnit, string> SizeCaptions = new( )
    {
        [DoctorSizeUnit.Bytes] = "{0} B",
        [DoctorSizeUnit.KiB] = "{0} KiB",
        [DoctorSizeUnit.MiB] = "{0} MiB"
    };

    private static readonly Dictionary<DoctorCompositorKind, string> CompositorCaptions = new( )
    {
        [DoctorCompositorKind.Hyprland] = "Hyprland",
        [DoctorCompositorKind.Sway] = "Sway"
    };

    private readonly IReadOnlyDictionary<DoctorSizeUnit, string> _sizes;

    private readonly IReadOnlyDictionary<DoctorCompositorKind, string> _compositors;
}
