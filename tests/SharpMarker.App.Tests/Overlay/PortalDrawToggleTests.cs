using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Services;
using SharpMarker.TestSupport;
using static SharpMarker.App.Tests.DaemonControlTests;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed partial class PortalDrawToggleTests
{
    [Theory]
    [InlineData( 249, DrawRequest.Sticky )]
    [InlineData( 250, DrawRequest.Off )]
    [InlineData( 1000, DrawRequest.Off )]
    public void APortalDrawToggleStartsAtOnceAndTheReleaseDecidesWhetherItStaysOn( int milliseconds, DrawRequest expected )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );

        PortalDrawToggle( daemon, pressed: true );
        Assert.True( daemon.Controller.DrawingKeyboard );
        Assert.Equal( DrawRequest.Held, daemon.Controller.State.Drawing.Requested );
        daemon.Controller.Handle( new FocusChanged( time.GetTimestamp( ), Keyboard: true, Pointer: false, Gained: true ) );
        Assert.False( daemon.Controller.PassingThrough );

        time.Advance( TimeSpan.FromMilliseconds( milliseconds ) );
        PortalDrawToggle( daemon, pressed: false );

        Assert.Equal( expected, daemon.Controller.State.Drawing.Requested );
        Assert.Equal( expected == DrawRequest.Off, daemon.Controller.PassingThrough );
    }

    [Theory]
    [InlineData( 40, DrawRequest.Held )]
    [InlineData( 350, null )]
    public void APortalDrawToggleReleasedBeforeShowingKeepsOnlyATap( int milliseconds, DrawRequest? expected )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );

        PortalDrawToggle( daemon, pressed: true );
        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );

        time.Advance( TimeSpan.FromMilliseconds( milliseconds ) );
        PortalDrawToggle( daemon, pressed: false );

        Assert.True( daemon.Pending.Passthrough );
        Assert.Equal( expected, daemon.Pending.Drawing );
    }

    [Fact]
    public void APortalTapExpiresEvenBeforeTheOverlayShows( )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        PortalDrawToggle( daemon, pressed: true );
        time.Advance( TimeSpan.FromMilliseconds( 40 ) );
        var release = new ShortcutReceived( new( "draw-toggle", false, 7 ), time.GetTimestamp( ) );

        time.Advance( TimeSpan.FromSeconds( 1 ) );
        daemon.Handle( release );

        Assert.True( daemon.Pending.Passthrough );
        Assert.Null( daemon.Pending.Drawing );
    }

    [Theory]
    [InlineData( 500, 500, true, DrawRequest.Sticky )]
    [InlineData( 500, 1100, true, DrawRequest.Sticky )]
    [InlineData( 1000, 1000, true, DrawRequest.Off )]
    [InlineData( 1000, 1000, false, DrawRequest.Off )]
    public void AReleasedPortalTapWaitsForTheKeyboardWithinItsWindow( int focusMs, int settleMs, bool gainsFocus, DrawRequest expected )
    {
        const int tapMilliseconds = 40;
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );

        PortalDrawToggle( daemon, pressed: true );
        time.Advance( TimeSpan.FromMilliseconds( tapMilliseconds ) );
        PortalDrawToggle( daemon, pressed: false );

        Assert.Equal( DrawRequest.Held, daemon.Controller.State.Drawing.Requested );
        Assert.True( daemon.Controller.AcquiringInput );

        time.Advance( TimeSpan.FromMilliseconds( focusMs - tapMilliseconds ) );
        if ( gainsFocus )
        {
            daemon.Controller.Handle( new FocusChanged( time.GetTimestamp( ), Keyboard: true, Pointer: false, Gained: true ) );
        }

        time.Advance( TimeSpan.FromMilliseconds( settleMs - focusMs ) );
        daemon.AfterOwnerStep( );

        Assert.Equal( expected, daemon.Controller.State.Drawing.Requested );
        if ( !gainsFocus )
        {
            daemon.Controller.Handle( new FocusChanged( time.GetTimestamp( ), Keyboard: true, Pointer: false, Gained: true ) );
            daemon.AfterOwnerStep( );

            Assert.Equal( DrawRequest.Off, daemon.Controller.State.Drawing.Requested );
        }
    }

    [Fact]
    public void ASecondTapTurnsDrawingOffOnThePressAndRepeatsDoNothing( )
    {
        using var daemon = new Daemon( time: new ManualTimeProvider( ) );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        PortalDrawToggle( daemon, pressed: true );
        PortalDrawToggle( daemon, pressed: false );

        PortalDrawToggle( daemon, pressed: true );

        Assert.Null( daemon.Pending.Drawing );
        PortalDrawToggle( daemon, pressed: true );
        PortalDrawToggle( daemon, pressed: false );
        Assert.Null( daemon.Pending.Drawing );
    }

    [Theory]
    [InlineData( false, 0 )]
    [InlineData( true, 0 )]
    [InlineData( false, 3 )]
    public void TheOffPressStopsSuppressingRepeatsWhenItsReleaseIsLost( bool shown, int repeats )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        if ( shown )
        {
            daemon.ShowThroughApplication( );
            daemon.PumpUntilShown( );
        }

        DrawRequest? Drawing( ) => shown ? daemon.Controller.State.Drawing.Requested : daemon.Pending.Drawing;

        daemon.Handle( new ActivationRequested( new( DaemonControl.DrawToggle, time.GetTimestamp( ) ) ) );
        Assert.Equal( DrawRequest.Sticky, Drawing( ) );
        var off = shown ? DrawRequest.Off : ( DrawRequest? ) null;

        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( off, Drawing( ) );

        for ( var repeat = 0; repeat < repeats; repeat++ )
        {
            time.Advance( TimeSpan.FromMilliseconds( 500 ) );
            PortalDrawToggle( daemon, pressed: true );

            Assert.Equal( off, Drawing( ) );
        }

        time.Advance( TimeSpan.FromSeconds( 1 ) );
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Held, Drawing( ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ExpiringPortalRepeatSuppressionDoesNotEndTheReplacementHold( bool lateRelease )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        PortalDrawToggle( daemon, pressed: true );
        daemon.Handle( new ActivationRequested( new( DaemonControl.DrawOn, time.GetTimestamp( ) ) ) );

        time.Advance( TimeSpan.FromSeconds( 1 ) );
        if ( lateRelease )
        {
            PortalDrawToggle( daemon, pressed: false );
        }

        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );

        PortalDrawToggle( daemon, pressed: true );

        Assert.Null( daemon.Pending.Drawing );
    }

    [Fact]
    public void ARepeatedPressDoesNotRestartTheHoldClock( )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        PortalDrawToggle( daemon, pressed: true );

        time.Advance( TimeSpan.FromMilliseconds( 200 ) );
        PortalDrawToggle( daemon, pressed: true );
        time.Advance( TimeSpan.FromMilliseconds( 100 ) );
        PortalDrawToggle( daemon, pressed: false );

        Assert.Null( daemon.Pending.Drawing );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ANewPortalPressWorksAfterDrawingIsCancelledWithoutARelease( bool escape )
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
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Off, daemon.Controller.State.Drawing.Requested );

        time.Advance( TimeSpan.FromSeconds( 1 ) );
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Held, daemon.Controller.State.Drawing.Requested );
    }

    [Fact]
    public void ANewPortalPressWorksAfterTeardownWithoutARelease( )
    {
        using var daemon = new Daemon( time: new ManualTimeProvider( ) );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        PortalDrawToggle( daemon, pressed: true );

        daemon.Showing.Hide( );
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );
    }

    [Fact]
    public void DelayedOwnerDeliveryDoesNotTurnAHoldIntoATap( )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        var pressed = new ShortcutReceived( new( "draw-toggle", true, 7 ), time.GetTimestamp( ) );
        time.Advance( TimeSpan.FromMilliseconds( 250 ) );
        var released = new ShortcutReceived( new( "draw-toggle", false, 7 ), time.GetTimestamp( ) );

        daemon.Handle( pressed );
        daemon.Handle( released );

        Assert.Null( daemon.Pending.Drawing );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void AReloadOrLockCancelsDrawingAndItsLateReleaseDoesNotLatchIt( bool reload )
    {
        using var daemon = new Daemon( time: new ManualTimeProvider( ) );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        PortalDrawToggle( daemon, pressed: true );

        daemon.Handle( reload ? new ShortcutsLost( 7 ) : new SessionLocked( ) );

        Assert.Null( daemon.Pending.Drawing );
        PortalDrawToggle( daemon, pressed: false );
        Assert.Null( daemon.Pending.Drawing );
    }

    [Fact]
    public void ThePortalDrawToggleCanReleaseWhileLocked( )
    {
        using var daemon = new Daemon( time: new ManualTimeProvider( ) );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        PortalDrawToggle( daemon, pressed: true );

        daemon.Handle( new SessionLocked( ) );
        PortalDrawToggle( daemon, pressed: false );
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );
    }

    [Fact]
    public void ANewPortalPressWorksAfterLockWithoutAnUnlockNotificationOrTheOldRelease( )
    {
        using var daemon = new Daemon( time: new ManualTimeProvider( ) );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        PortalDrawToggle( daemon, pressed: true );

        daemon.Handle( new SessionLocked( ) );
        Assert.Null( daemon.Pending.Drawing );
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );
    }

    [Fact]
    public void ANewPortalPressWorksAfterARefusedShowingWithoutTheOldRelease( )
    {
        using var daemon = new Daemon( time: new ManualTimeProvider( ) );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        var operation = daemon.Controller.State.Operations.Admit( OperationSlot.Configurator, daemon.Controller.UiText.Operations );
        Assert.True( operation.Accepted );

        PortalDrawToggle( daemon, pressed: true );
        daemon.ApplyLifecycleWithoutCompositor( );

        Assert.Null( daemon.Pending.Drawing );
        Assert.True( daemon.Controller.State.Operations.Complete( operation.Id, out _ ) );
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );
    }

    [Fact]
    public void ANewPortalSessionCanDrawEvenIfTheOldReleaseNeverArrived( )
    {
        using var daemon = new Daemon( time: new ManualTimeProvider( ) );
        using var old = Shortcuts( daemon, generation: 7 );
        PortalDrawToggle( daemon, pressed: true );
        daemon.Handle( new ShortcutsLost( 7 ) );
        using var current = Shortcuts( daemon, generation: 8 );

        daemon.Handle( new ShortcutReceived( new( "draw-toggle", true, 8 ) ) );
        daemon.Handle( new ShortcutsLost( 7 ) );
        PortalDrawToggle( daemon, pressed: false );

        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );
        daemon.Handle( new ShortcutReceived( new( "draw-toggle", false, 8 ) ) );
        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );
    }

    [Fact]
    public void ANewPortalPressWorksAfterTheKeyboardDeadlineWithoutTheOldRelease( )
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
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Off, daemon.Controller.State.Drawing.Requested );

        time.Advance( TimeSpan.FromSeconds( 1 ) );
        PortalDrawToggle( daemon, pressed: true );

        Assert.Equal( DrawRequest.Held, daemon.Controller.State.Drawing.Requested );
    }

    [Fact]
    public void APortalReleaseDoesNotChangeADedicatedHoldThatReplacedIt( )
    {
        using var daemon = new Daemon( time: new ManualTimeProvider( ) );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        PortalDrawToggle( daemon, pressed: true );
        daemon.Handle( new ShortcutReceived( new( "draw-hold", true, 7 ) ) );

        PortalDrawToggle( daemon, pressed: false );

        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );
    }

    [Fact]
    public void TheCommandLineDrawToggleLatchesWithoutARelease( )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );

        daemon.Handle( new ActivationRequested( new( DaemonControl.DrawToggle, time.GetTimestamp( ) ) ) );
        time.Advance( TimeSpan.FromSeconds( 10 ) );
        PortalDrawToggle( daemon, pressed: false );

        Assert.Equal( DrawRequest.Sticky, daemon.Pending.Drawing );
        daemon.Handle( new ActivationRequested( new( DaemonControl.DrawToggle, time.GetTimestamp( ) ) ) );
        Assert.Null( daemon.Pending.Drawing );
    }

    [Theory]
    [InlineData( "--draw-toggle" )]
    [InlineData( "--light-draw-toggle" )]
    public void ACommandLineToggleCancelsThePendingPortalDrawToggle( string option )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        var control = Assert.IsType<DaemonControl>( LaunchOptions.Parse( [option] ).Control );
        PortalDrawToggle( daemon, pressed: true );

        daemon.Handle( new ActivationRequested( new( control, time.GetTimestamp( ) ) ) );
        PortalDrawToggle( daemon, pressed: true );
        PortalDrawToggle( daemon, pressed: false );

        Assert.True( daemon.Pending.Passthrough );
        Assert.Null( daemon.Pending.Drawing );
    }

    [Fact]
    public void AReleaseFromADifferentDrawingKeyDoesNotEndThePortalDrawToggle( )
    {
        using var daemon = new Daemon( time: new ManualTimeProvider( ) );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        PortalDrawToggle( daemon, pressed: true );

        daemon.Handle( new ShortcutReceived( new( "draw-hold", false, 7 ) ) );

        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );
    }

    [Fact]
    public void AnEarlyCommandLineReleaseBlocksItsLatePressDuringAPortalHold( )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        PortalDrawToggle( daemon, pressed: true );
        time.Advance( TimeSpan.FromMilliseconds( 20 ) );
        var pressTime = time.GetTimestamp( );
        time.Advance( TimeSpan.FromMilliseconds( 20 ) );

        daemon.Handle( new ActivationRequested( new( DaemonControl.DrawOff, time.GetTimestamp( ) ) ) );

        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );

        daemon.Handle( new ActivationRequested( new( DaemonControl.DrawOn, pressTime ) ) );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        PortalDrawToggle( daemon, pressed: false );

        Assert.Null( daemon.Pending.Drawing );
    }

    [Fact]
    public void AReleasedTapDoesNotReviveDrawingAfterTheKeyboardWasLost( )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        PortalDrawToggle( daemon, pressed: true );
        daemon.Controller.Handle( new FocusChanged( time.GetTimestamp( ), Keyboard: true, Pointer: false, Gained: true ) );

        daemon.Controller.Handle( new FocusChanged( time.GetTimestamp( ), Keyboard: true, Pointer: false, Gained: false ) );
        PortalDrawToggle( daemon, pressed: false );

        Assert.True( daemon.Controller.PassingThrough );
        Assert.Equal( DrawRequest.Off, daemon.Controller.State.Drawing.Requested );
    }

    [Fact]
    public void ThePortalDrawToggleClosesReplayBeforeTheFirstStroke( )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );

        var app = daemon.Controller;
        var now = time.GetTimestamp( );
        daemon.Run( app.Handle( new PointerButton( now, new( 250, 300 ), MouseButton.Left, true, Modifiers.None ) ) );
        daemon.Run( app.Handle( new PointerMoved( now, new( 400, 350 ), PointerButtons.Left, Modifiers.None ) ) );
        daemon.Run( app.Handle( new PointerButton( now, new( 400, 350 ), MouseButton.Left, false, Modifiers.None ) ) );

        daemon.Run( app.Execute( CommandNames.ReplayDrawing ) );

        Assert.NotSame( app.State.Scene, app.State.ShownScene );

        PortalDrawToggle( daemon, pressed: true );

        Assert.Same( app.State.Scene, app.State.ShownScene );
        Assert.Equal( DrawRequest.Held, app.State.Drawing.Requested );
    }

    private static void PortalDrawToggle( Daemon daemon, bool pressed ) => daemon.Handle( new ShortcutReceived( new( "draw-toggle", pressed, 7 ) ) );
}
