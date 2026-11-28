using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class NoticeButtonTests
{
    /// <summary>Focus mode's notice offers Restore, as Wayscriber's does; it leaves the mode, so the chrome comes back.</summary>
    [Fact]
    public void FocusModeOffersRestore( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleFocusMode );

        Assert.Equal( "Focus mode · F9 to leave", Message( s, "chrome-mode" ) );
        Assert.Equal( ["Restore"], Buttons( s, "chrome-mode" ) );

        Click( s, "chrome-mode:toggle_focus_mode" );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.Equal( "Focus mode off", s.App.State.Notices.Text );
        Assert.DoesNotContain( "chrome-mode", s.Surfaces );
    }

    /// <summary>
    /// Presenter mode's notice offers Exit, as Wayscriber's does. Leaving the mode another way takes the toast away with it, and switching to
    /// Focus mode offers Focus mode's Restore instead.
    /// </summary>
    [Fact]
    public void PresenterModeOffersExitAndLeavingAnotherWayClosesIt( )
    {
        var s = Scenario.Start( );
        s.PressDefaultKey( CommandNames.TogglePresenterMode, "Ctrl+Shift+M" );

        Assert.Equal( "Presenter mode · Ctrl+Shift+M to leave", Message( s, "chrome-mode" ) );
        Assert.Equal( ["Exit"], Buttons( s, "chrome-mode" ) );

        Click( s, "chrome-mode:toggle_presenter_mode" );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.Equal( "Presenter mode off", s.App.State.Notices.Text );

        s
            .PressDefaultKey( CommandNames.TogglePresenterMode, "Ctrl+Shift+M" )
            .Command( CommandNames.ToggleFocusMode );

        Assert.Equal( ["Restore"], Buttons( s, "chrome-mode" ) );

        s.PressDefaultKey( CommandNames.ToggleToolbar, "Shift+F9" );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.DoesNotContain( "chrome-mode", s.Surfaces );
    }

    /// <summary>
    /// Copy text from screen on a board is refused with a notice that offers the live desktop, as Wayscriber's OCR notice does; there the
    /// command can run. Other refusals of the same kind stay plain notices.
    /// </summary>
    [Fact]
    public void CopyTextFromScreenOnABoardOffersTheLiveDesktop( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Key( TestKeys.CtrlShiftX );

        Assert.Equal( "Only on the live desktop", Message( s, "live-desktop" ) );
        Assert.Equal( ["Live desktop"], Buttons( s, "live-desktop" ) );
        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );

        Click( s, "live-desktop:return_to_transparent" );

        Assert.Equal( BoardId.Overlay, s.Scene.Board );
        Assert.DoesNotContain( "live-desktop", s.Surfaces );
        Assert.True( s.App.Availability( CommandNames.CopyTextFromScreen )
            .Available );

        s
            .Command( CommandNames.ToggleWhiteboard )
            .Key( TestKeys.CtrlShiftF );

        Assert.Equal( "Only on the live desktop", s.App.State.Notices.Text );
        Assert.DoesNotContain( "live-desktop", s.Surfaces );
    }

    /// <summary>The notices and their buttons speak the interface language; the button still runs the same command.</summary>
    [Fact]
    public void TheNoticesAndTheirButtonsSpeakChinese( )
    {
        var s = Scenario
            .Start( uiText: UiText.SimplifiedChinese )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.DeleteScene );

        Assert.Equal( "已删除页面：Page 2", Message( s, "page-deleted" ) );
        Assert.Equal( ["撤销"], Buttons( s, "page-deleted" ) );

        s.Command( CommandNames.DeleteBoard, BoardId.Whiteboard );
        Assert.Equal( "已删除画板：Whiteboard", Message( s, "board-deleted" ) );

        s.Command( CommandNames.TogglePresenterMode );
        Assert.Equal( ["退出"], Buttons( s, "chrome-mode" ) );
        s.Command( CommandNames.ToggleFocusMode );
        Assert.Equal( ["恢复"], Buttons( s, "chrome-mode" ) );
        s.Command( CommandNames.ToggleFocusMode );

        s
            .Command( CommandNames.ToggleBlackboard )
            .Key( TestKeys.CtrlShiftX );

        Assert.Equal( ["实时桌面"], Buttons( s, "live-desktop" ) );
        Click( s, "live-desktop:return_to_transparent" );
        Assert.Equal( BoardId.Overlay, s.Scene.Board );
    }
}
