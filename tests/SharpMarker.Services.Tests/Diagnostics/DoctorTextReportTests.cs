using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Services.Tests;

public sealed class DoctorTextReportTests
{
    [Fact]
    public void TheNotificationFeatureHasBothLanguageCaptions( )
    {
        Assert.Equal( "desktop notifications", new EnglishDoctorText( ).Features[DoctorFeature.DesktopNotifications] );
        Assert.Equal( "桌面通知", new SimplifiedChineseDoctorText( ).Features[DoctorFeature.DesktopNotifications] );
    }

    [Fact]
    public void TheGlobalShortcutsRowNamesTheTapOrHoldBindingInBothLanguages( )
    {
        var english = new EnglishDoctorText( ).Features[DoctorFeature.GlobalShortcuts];
        var chinese = new SimplifiedChineseDoctorText( ).Features[DoctorFeature.GlobalShortcuts];

        Assert.Contains( "wayscriber:draw-toggle (tap to switch drawing, hold to draw)", english, StringComparison.Ordinal );
        Assert.Contains( "wayscriber:draw-toggle（轻按切换绘制，按住临时绘制）", chinese, StringComparison.Ordinal );
    }

    [Fact]
    public void TheReportListsEverySectionWithAlignedStatusLabelValueAndDetail( )
    {
        var text = DoctorSamples.Text( DoctorSamples.Report( ) );

        Assert.Equal( """
                      5 need a look
                      Wayscriber diagnostics · Generated 2026-10-29 09:30:15 UTC

                      Commands received
                        info     Commands received  Unsupported by this daemon; restart after updating

                      Performance
                        info     Performance  Performance diagnostics are unavailable; the daemon may be stopped or older.

                      Build
                        ok       Version     0.1.0
                        ok       Commit      3e09831f79b3898e161dffcb6f60b8ec852a84be
                        info     Platform    linux-x64
                        info     Native AOT  yes
                        info     Runtime     .NET 11.0.0
                        info     Executable  ~/.local/bin/wayscriber

                      Desktop
                        info     Desktop          Hyprland
                        ok       Session type     wayland
                        ok       Wayland display  wayland-1
                        info     Compositor       Hyprland 0.56.2

                      Wayland protocols
                        ok       wl_compositor                      v6 · the overlay · required
                        ok       zwlr_layer_shell_v1                v5 · the overlay · the overlay needs layer-shell or xdg-shell
                        warn     ext_image_copy_capture_manager_v1  missing · freeze, zoom, eyedropper and screenshots with drawings

                      Desktop portals
                        ok       org.freedesktop.portal.FileChooser  v4 · file dialogs

                      External tools
                        warn     tesseract  5.5.3 · Copy text from screen · languages: eng, osd · no language data for deu
                        warn     wl-copy    missing · copy and paste

                      Background
                        ok       Tray host        present
                        ok       Daemon           running, process 4242, up 2 h 5 min
                        ok       User service     installed
                        ok       Service enabled  enabled
                        ok       Service active   active
                        info     Desktop entry    not installed

                      Keys Hyprland takes first
                        warn     Help                   F1 · exec kitty
                        info     Copy text from screen  Ctrl+Shift+X · Wayscriber: copy text · runs Wayscriber

                      Files
                        ok       Configuration         ~/.config/wayscriber/config.json · 5.8 KiB · modified 2026-10-29 07:30 UTC
                        ok       State and log folder  ~/.local/state/wayscriber · folder · modified 2026-10-29 09:25 UTC
                        info     Log file              ~/.local/state/wayscriber/wayscriber.log · not created yet

                      Language
                        ok       Interface language   zh-CN
                        info     Language setting     auto
                        info     WAYSCRIBER_LANGUAGE  not set
                        missing  Chinese font         no installed font draws Chinese

                      """, text );
    }

    [Fact]
    public void WithoutAWaylandDisplayTheProtocolSectionSaysSoInOneRow( )
    {
        var report = DoctorSamples.Report( ) with { Wayland = new( DoctorReach.Unset, null, [] ) };

        var text = DoctorSamples.Text( report );

        Assert.Contains( "Wayland protocols\n  missing  Registry  No Wayland display: WAYLAND_DISPLAY is not set\n", text );
    }

    [Fact]
    public void ShortDurationsAndSmallFilesUseTheirOwnUnits( )
    {
        var report = DoctorSamples.Report( );
        report = report with
        {
            Background = report.Background with { Daemon = new( true, 7, 42 ) },
            Paths =
            [
                new( DoctorPathId.Ui, "~/ui.json", true, false, 823, DoctorSamples.Generated ),
                new( DoctorPathId.Session, "~/s", true, false, 3_250_000, null )
            ]
        };

        var text = DoctorSamples.Text( report );

        Assert.Contains( "running, process 7, up 42 s", text );
        Assert.Contains( "~/ui.json · 823 B · modified 2026-10-29 09:30 UTC", text );
        Assert.Contains( "~/s · 3.1 MiB\n", text );
    }
}
