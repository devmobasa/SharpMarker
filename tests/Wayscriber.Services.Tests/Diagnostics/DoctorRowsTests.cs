using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Services.Diagnostics;

namespace Wayscriber.Services.Tests;

public sealed class DoctorRowsTests
{
    private static readonly EnglishDoctorText Text = new( );

    [Theory]
    [InlineData( true, null, DoctorStatus.Ok )]
    [InlineData( false, "portal refused", DoctorStatus.Warning )]
    public void ToggleBindingIsReportedSeparatelyFromThePortalInterface( bool bound, string? failure, DoctorStatus expected )
    {
        var report = DoctorSamples.Report( ) with
        {
            CommandsReceived = new( ReceivedCommandsState.Available, [] )
            { ToggleShortcut = new( bound, "<Super>g", failure ) }
        };

        var row = Section( report, DoctorSectionId.Portals ).Rows[^1];

        Assert.Equal( "Show or hide overlay shortcut", row.Label );
        Assert.Equal( expected, row.Status );
        Assert.Contains( "<Super>g", row.Detail );
        if ( failure is not null )
        {
            Assert.Contains( failure, row.Detail );
        }
    }

    [Fact]
    public void AMissingRequiredGlobalIsMissingAndAMissingOptionalOneIsAWarning( )
    {
        var rows = WaylandRows(
            new( "wl_shm", null, DoctorNeed.Required, [DoctorFeature.Buffers] ),
            new( "zwlr_layer_shell_v1", 5, DoctorNeed.Alternative, [DoctorFeature.Overlay] ),
            new( "wp_presentation", null, DoctorNeed.Optional, [DoctorFeature.FrameTiming] ) );

        Assert.Equal( [DoctorStatus.Missing, DoctorStatus.Ok, DoctorStatus.Warning], rows.Select( row => row.Status ) );
        Assert.Equal( ["missing", "v5", "missing"], rows.Select( row => row.Value ) );
    }

    [Fact]
    public void AMissingShellIsOnlyInformationWhileTheOtherShellIsPresent( )
    {
        var one = WaylandRows(
            new( "zwlr_layer_shell_v1", null, DoctorNeed.Alternative, [DoctorFeature.Overlay] ),
            new( "xdg_wm_base", 6, DoctorNeed.Alternative, [DoctorFeature.OverlayFallback] ) );

        var neither = WaylandRows(
            new( "zwlr_layer_shell_v1", null, DoctorNeed.Alternative, [DoctorFeature.Overlay] ),
            new( "xdg_wm_base", null, DoctorNeed.Alternative, [DoctorFeature.OverlayFallback] ) );

        Assert.Equal( [DoctorStatus.Info, DoctorStatus.Ok], one.Select( row => row.Status ) );
        Assert.Equal( [DoctorStatus.Missing, DoctorStatus.Missing], neither.Select( row => row.Status ) );
    }

    [Fact]
    public void AMissingScrollPassthroughBackendIsOnlyInformationWhileTheOtherBackendIsPresent( )
    {
        var wlroots = WaylandRows(
            new( "zwlr_virtual_pointer_manager_v1", 2, DoctorNeed.Optional, [DoctorFeature.ScrollPassthrough] ),
            new( "org_kde_kwin_fake_input", null, DoctorNeed.Optional, [DoctorFeature.ScrollPassthrough] ) );

        var kwin = WaylandRows(
            new( "zwlr_virtual_pointer_manager_v1", null, DoctorNeed.Optional, [DoctorFeature.ScrollPassthrough] ),
            new( "org_kde_kwin_fake_input", 4, DoctorNeed.Optional, [DoctorFeature.ScrollPassthrough] ) );

        var neither = WaylandRows(
            new( "zwlr_virtual_pointer_manager_v1", null, DoctorNeed.Optional, [DoctorFeature.ScrollPassthrough] ),
            new( "org_kde_kwin_fake_input", null, DoctorNeed.Optional, [DoctorFeature.ScrollPassthrough] ) );

        Assert.Equal( [DoctorStatus.Ok, DoctorStatus.Info], wlroots.Select( row => row.Status ) );
        Assert.Equal( [DoctorStatus.Info, DoctorStatus.Ok], kwin.Select( row => row.Status ) );
        Assert.Equal( [DoctorStatus.Warning, DoctorStatus.Warning], neither.Select( row => row.Status ) );
    }

    [Theory]
    [InlineData( DoctorReach.Unset, DoctorStatus.Missing, "No Wayland display: WAYLAND_DISPLAY is not set" )]
    [InlineData( DoctorReach.Failed, DoctorStatus.Missing, "failed: refused" )]
    public void AnUnreachedRegistryIsOneRowThatSaysWhy( DoctorReach reach, DoctorStatus status, string value )
    {
        var report = DoctorSamples.Report( ) with { Wayland = new( reach, "refused", [] ) };

        var row = Assert.Single( Section( report, DoctorSectionId.Wayland ).Rows );

        Assert.Equal( new DoctorRow( "Registry", value, status ), row );
    }

    [Fact]
    public void AMissingChineseFontMattersOnlyForTheChineseInterface( )
    {
        var chinese = DoctorSamples.Report( );
        var english = chinese with { Language = chinese.Language with { Code = UiLanguageNames.English } };
        var covered = chinese with { Language = chinese.Language with { ChineseFont = "Noto Sans CJK SC" } };

        Assert.Equal( DoctorStatus.Missing, Section( chinese, DoctorSectionId.Language ).Rows[^1].Status );
        Assert.Equal( DoctorStatus.Info, Section( english, DoctorSectionId.Language ).Rows[^1].Status );
        Assert.Equal( new DoctorRow( "Chinese font", "Noto Sans CJK SC", DoctorStatus.Ok ), Section( covered, DoctorSectionId.Language ).Rows[^1] );
    }

    [Fact]
    public void ATesseractWhoseLanguagesCouldNotBeReadIsAWarningThatSaysWhy( )
    {
        var unread = new DoctorTool( "tesseract", DoctorToolState.Found, "5.5.3", [], [], [DoctorFeature.CopyTextFromScreen], "Timeout" );
        var report = DoctorSamples.Report( ) with { Tools = [unread] };

        var row = Assert.Single( Section( report, DoctorSectionId.Tools ).Rows );

        Assert.Equal( (DoctorStatus.Warning, "5.5.3"), (row.Status, row.Value) );
        Assert.EndsWith( "languages: failed: Timeout", row.Detail );
    }

    [Fact]
    public void AnFfmpegWithoutAnH264EncoderIsAWarningThatNamesThem( )
    {
        var ffmpeg = new DoctorTool( "ffmpeg", DoctorToolState.Found, "8.0", [], [], [DoctorFeature.ReplayExport], null )
        {
            MissingEncoders = ["libx264", "libopenh264"]
        };
        var report = DoctorSamples.Report( ) with { Tools = [ffmpeg] };

        var row = Assert.Single( Section( report, DoctorSectionId.Tools ).Rows );

        Assert.Equal( (DoctorStatus.Warning, "8.0"), (row.Status, row.Value) );
        Assert.EndsWith( "no H.264 encoder for MP4 replays (libx264, libopenh264)", row.Detail );
    }

    [Fact]
    public void TheSectionsFollowTheReportOrderInTheSelectedLanguage( )
    {
        var sections = DoctorRows.Build( DoctorSamples.Report( ), new SimplifiedChineseDoctorText( ) );

        Assert.Equal( Enum.GetValues<DoctorSectionId>( ), sections.Select( section => section.Id ) );
        Assert.Equal( ["收到的命令", "性能", "构建", "桌面", "Wayland 协议", "桌面门户", "外部工具", "后台", "Hyprland 先占用的按键", "文件", "语言"],
            sections.Select( section => section.Title ) );
        var background = sections.Single( section => section.Id == DoctorSectionId.Background );
        Assert.Equal( "正在运行，进程 4242，已运行 2 小时 5 分", background.Rows[1].Value );
    }

    [Fact]
    public void EveryCaptionTableCoversItsWholeEnumInBothLanguages( )
    {
        foreach ( DoctorText text in new DoctorText[] { new EnglishDoctorText( ), new SimplifiedChineseDoctorText( ) } )
        {
            Assert.Equal( Enum.GetValues<DoctorSectionId>( ).Length, text.Sections.Count );
            Assert.Equal( Enum.GetValues<DoctorLabel>( ).Length, text.Labels.Count );
            Assert.Equal( Enum.GetValues<DoctorStatus>( ).Length, text.Statuses.Count );
            Assert.Equal( Enum.GetValues<DoctorFeature>( ).Length, text.Features.Count );
            Assert.Equal( Enum.GetValues<DoctorPathId>( ).Length, text.Paths.Count );
            Assert.Equal( Enum.GetValues<Integration.SetupFileState>( ).Length, text.FileStates.Count );
        }
    }

    private static ImmutableArray<DoctorRow> WaylandRows( params DoctorProtocol[] protocols ) =>
        Section( DoctorSamples.Report( ) with { Wayland = new( DoctorReach.Reached, null, [.. protocols] ) }, DoctorSectionId.Wayland ).Rows;

    private static DoctorSection Section( DoctorReport report, DoctorSectionId id ) => DoctorRows
        .Build( report, Text )
        .Single( section => section.Id == id );
}
