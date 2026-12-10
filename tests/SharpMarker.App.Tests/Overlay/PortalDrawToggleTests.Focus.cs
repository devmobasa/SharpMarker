using SharpMarker.Config;
using SharpMarker.TestSupport;
using static SharpMarker.App.Tests.DaemonControlTests;

namespace SharpMarker.App.Tests;

public sealed partial class PortalDrawToggleTests
{
    [Theory]
    [InlineData( true, UiLanguageNames.English )]
    [InlineData( false, UiLanguageNames.SimplifiedChinese )]
    public void ARefusedPortalPressStaysSuppressedAfterTheQuestionCloses( bool release, string language )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time, language: language );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        ShowingInternals.Move( daemon.Showing, new ShowingState.Open( null!, Finished: true ) );
        var app = daemon.Controller;
        app.PassthroughSupported = true;
        app.DirectCapture = true;
        var question = Assert.IsType<ScreenQuestion>( app.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli ) );

        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Off, app.State.Drawing.Requested );
        Assert.Equal( app.UiText.Capture.QuestionFinishFirst, app.State.Notices.Text );

        daemon.Run( app.EndScreenQuestion( question ) );
        time.Advance( TimeSpan.FromMilliseconds( 500 ) );
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Off, app.State.Drawing.Requested );

        if ( release )
        {
            PortalDrawToggle( daemon, pressed: false );
        }
        else
        {
            time.Advance( TimeSpan.FromSeconds( 1 ) );
        }

        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Held, app.State.Drawing.Requested );
    }

    [Fact]
    public void APortalTapReleasedInTimeExpiresBeforeItsFirstFrame( )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        PortalDrawToggle( daemon, pressed: true );
        time.Advance( TimeSpan.FromMilliseconds( 40 ) );
        PortalDrawToggle( daemon, pressed: false );

        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );

        daemon.ShowThroughApplication( );
        time.Advance( TimeSpan.FromMilliseconds( 960 ) );
        daemon.PumpUntilShown( settleOwner: false );

        Assert.True( daemon.Controller.PassingThrough );
        Assert.Equal( DrawRequest.Off, daemon.Controller.State.Drawing.Requested );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void RepeatsStaySuppressedAfterDrawingIsCancelledUntilRelease( bool escape )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        PortalDrawToggle( daemon, pressed: true );
        daemon.Controller.Handle( new FocusChanged( time.GetTimestamp( ), Keyboard: true, Pointer: false, Gained: true ) );

        if ( escape )
        {
            daemon.Controller.Handle( new KeyEvent( time.GetTimestamp( ), KeyCode.Escape, "", Pressed: true, Repeat: false, Modifiers.None ) );
        }
        else
        {
            daemon.Controller.Execute( CommandNames.PassthroughDrawToggle );
        }

        Assert.Equal( DrawRequest.Off, daemon.Controller.State.Drawing.Requested );

        time.Advance( TimeSpan.FromMilliseconds( 200 ) );
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Off, daemon.Controller.State.Drawing.Requested );

        PortalDrawToggle( daemon, pressed: false );
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Held, daemon.Controller.State.Drawing.Requested );
    }

    [Fact]
    public void RepeatsStaySuppressedAfterTheKeyboardDeadlineUntilRelease( )
    {
        var time = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        PortalDrawToggle( daemon, pressed: true );
        Assert.True( daemon.Controller.AcquiringInput );

        time.Advance( TimeSpan.FromSeconds( 1 ) );
        daemon.PumpUntil( ( ) => daemon.Controller.PassingThrough && !daemon.Controller.AcquiringInput );

        time.Advance( TimeSpan.FromMilliseconds( 200 ) );
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Off, daemon.Controller.State.Drawing.Requested );

        PortalDrawToggle( daemon, pressed: false );
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Held, daemon.Controller.State.Drawing.Requested );
    }

    [Fact]
    public void RepeatsStaySuppressedWhenShowingOpensWithoutPassthrough( )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        PortalDrawToggle( daemon, pressed: true );
        daemon.Showing.Passthrough( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );

        Assert.False( daemon.Controller.Passthrough );
        daemon.Run( daemon.Controller.Execute( CommandNames.TogglePassthrough ) );
        Assert.True( daemon.Controller.Passthrough );

        time.Advance( TimeSpan.FromMilliseconds( 200 ) );
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Off, daemon.Controller.State.Drawing.Requested );

        PortalDrawToggle( daemon, pressed: false );
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Held, daemon.Controller.State.Drawing.Requested );
    }
}
