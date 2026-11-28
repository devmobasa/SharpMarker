using SharpMarker.Config;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Integration;

namespace SharpMarker.Configurator.Tests;

/// <summary>A fixed report with every status, as the overlay executable would write it, for the Diagnostics page and its screenshots.</summary>
internal static class DiagnosticsSamples
{
    internal static DoctorReport Report( ) => new( 1, new( 2026, 10, 29, 9, 30, 15, TimeSpan.Zero ),
        new( "0.1.0", "3e09831f79b3898e161dffcb6f60b8ec852a84be", "linux-x64", true, ".NET 11.0.0", "~/.local/bin/wayscriber" ),
        new( "Hyprland", "wayland", "wayland-1", new( DoctorCompositorKind.Hyprland, "0.56.2" ) ),
        new( DoctorReach.Reached, null,
        [
            new( "wl_compositor", 6, DoctorNeed.Required, [DoctorFeature.Overlay] ),
            new( "zwlr_layer_shell_v1", 5, DoctorNeed.Alternative, [DoctorFeature.Overlay] ),
            new( "ext_image_copy_capture_manager_v1", null, DoctorNeed.Optional, [DoctorFeature.ScreenCapture] )
        ] ),
        new( DoctorReach.Reached, null, [new( "org.freedesktop.portal.FileChooser", 4, [DoctorFeature.FileDialogs] )] ),
        [
            new( "tesseract", DoctorToolState.Found, "5.5.3", ["eng", "osd"], ["deu"], [DoctorFeature.CopyTextFromScreen], null ),
            new( "wl-copy", DoctorToolState.Found, "wl-clipboard 2.3.0", [], [], [DoctorFeature.Clipboard], null )
        ],
        new( new( DoctorReach.Reached, true, null ), new( true, 4242, 7_500 ),
            new( SetupFileState.Installed, SetupFileState.NotInstalled, "enabled", "active", null ) ),
        new( DoctorHyprlandState.Read, null,
        [
            new( "present.toggle-help", "F1", "exec kitty", false ),
            new( "capture.copy-text-from-screen", "Ctrl+Shift+X", "Wayscriber: copy text", true )
        ] ),
        [
            new( DoctorPathId.Config, "~/.config/wayscriber/config.json", true, false, 5_939, new( 2026, 10, 29, 7, 30, 0, TimeSpan.Zero ) ),
            new( DoctorPathId.Log, "~/.local/state/wayscriber/wayscriber.log", false, false, null, null )
        ],
        new( UiLanguageNames.SimplifiedChinese, UiLanguageNames.Automatic, null, null ) );
}
