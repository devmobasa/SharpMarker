using Wayscriber.App;
using Wayscriber.Config;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

/// <summary>
/// Drawing requests from outside the overlay: a hold shows a hidden overlay passing through with drawing, a release before its first frame
/// opens it passing through, the command line's separate processes are ordered as well as their start times allow, and a hold that never
/// gets the keyboard retires.
/// </summary>
public sealed partial class DaemonControlTests
{
    [Fact]
    public void AHoldWhileHiddenShowsPassingThroughAndDrawsFromTheFirstFrame( )
    {
        using var daemon = new Daemon( );

        daemon.Handle( new DrawRequested( DrawAction.Press ) );

        Assert.Equal( DaemonAction.Show, daemon.QueuedAction );
        Assert.True( daemon.Pending.Passthrough );
        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );
        Assert.True( daemon.Controller.Passthrough );
        Assert.Equal( DrawRequest.Held, daemon.Controller.State.Drawing.Requested );
    }

    [Fact]
    public void AReleaseBeforeTheFirstFrameOpensPassingThroughWithoutDrawing( )
    {
        using var daemon = new Daemon( );

        daemon.Handle( new DrawRequested( DrawAction.Press ) );
        daemon.Handle( new DrawRequested( DrawAction.Release ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );

        Assert.True( daemon.Controller.Passthrough );
        Assert.Equal( DrawRequest.Off, daemon.Controller.State.Drawing.Requested );
    }

    [Fact]
    public void ACommandLineReleaseWithNoHoldSwallowsItsLatePress( )
    {
        using var daemon = new Daemon( );
        var now = TimeProvider.System.GetTimestamp( );

        daemon.Handle( new DrawRequested( DrawAction.Release, now ) );
        daemon.Handle( new DrawRequested( DrawAction.Press, now - 10 ) );

        Assert.Equal( DaemonAction.None, daemon.QueuedAction );
        Assert.Null( daemon.Pending.Drawing );

        // The tombstone is consumed: the next press shows the overlay as usual.
        daemon.Handle( new DrawRequested( DrawAction.Press, now + 10 ) );
        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );
    }

    [Fact]
    public void APressBeyondTheTombstoneWindowStillHolds( )
    {
        var clock = new ManualTimeProvider( );
        using var daemon = new Daemon( time: clock );
        daemon.Handle( new DrawRequested( DrawAction.Release, clock.GetTimestamp( ) ) );

        clock.Advance( DrawingRequestLifecycle.TombstoneWindow + TimeSpan.FromMilliseconds( 50 ) );
        daemon.Handle( new DrawRequested( DrawAction.Press, clock.GetTimestamp( ) ) );

        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );
    }

    [Fact]
    public void ACommandLineReleaseNeverEndsAHoldPressedAfterItStarted( )
    {
        using var daemon = new Daemon( );
        var now = TimeProvider.System.GetTimestamp( );

        daemon.Handle( new DrawRequested( DrawAction.Press, now ) );
        daemon.Handle( new DrawRequested( DrawAction.Release, now - 1 ) );

        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );
        daemon.Handle( new DrawRequested( DrawAction.Release, now + 1 ) );
        Assert.Null( daemon.Pending.Drawing );
    }

    [Fact]
    public void AHoldThatNeverGetsTheKeyboardRetiresAtItsDeadline( )
    {
        using var daemon = new Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.Controller.Execute( CommandNames.TogglePassthrough );

        daemon.Handle( new DrawRequested( DrawAction.Press ) );
        Assert.True( daemon.Controller.AcquiringInput );
        var generation = Assert.IsType<long>( ShowingInternals.Field( daemon.Showing.Drawing, "_heldGeneration" ) );

        daemon.Handle( new HoldDeadline( generation ) );

        Assert.Equal( DrawRequest.Off, daemon.Controller.State.Drawing.Requested );
        Assert.True( daemon.Controller.PassingThrough );
        Assert.Null( ShowingInternals.Field( daemon.Showing.Drawing, "_heldGeneration" ) );
    }

    [Fact]
    public void ADeadlineForAnOlderHoldChangesNothing( )
    {
        using var daemon = new Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.Controller.Execute( CommandNames.TogglePassthrough );
        daemon.Handle( new DrawRequested( DrawAction.Press ) );
        var older = Assert.IsType<long>( ShowingInternals.Field( daemon.Showing.Drawing, "_heldGeneration" ) );
        daemon.Handle( new DrawRequested( DrawAction.Release ) );
        daemon.Handle( new DrawRequested( DrawAction.Press ) );

        daemon.Handle( new HoldDeadline( older ) );

        Assert.Equal( DrawRequest.Held, daemon.Controller.State.Drawing.Requested );
    }

    [Fact]
    public void OnlyEdgesOfTheCurrentShortcutsGenerationAct( )
    {
        using var daemon = new Daemon( );
        using var shortcuts = Shortcuts( daemon, generation: 7 );

        daemon.Handle( new ShortcutReceived( new( "draw-hold", true, 6 ) ) );
        Assert.Null( daemon.Pending.Drawing );

        daemon.Handle( new ShortcutReceived( new( "draw-hold", true, 7 ) ) );
        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );
        daemon.Handle( new ShortcutReceived( new( "draw-hold", false, 7 ) ) );
        Assert.Null( daemon.Pending.Drawing );
        Assert.True( daemon.Pending.Passthrough );
    }

    [Theory]
    [InlineData( "lost" )]
    [InlineData( "locked" )]
    public void ALostSourceOrASessionLockEndsAHold( string cause )
    {
        using var daemon = new Daemon( );
        using var shortcuts = Shortcuts( daemon, generation: 3 );
        daemon.Handle( new ShortcutReceived( new( "draw-hold", true, 3 ) ) );

        daemon.Handle( cause == "lost" ? new ShortcutsLost( 3 ) : new SessionLocked( ) );

        Assert.Null( daemon.Pending.Drawing );
    }

    [Theory]
    [InlineData( "press", DrawRequest.Held )]
    [InlineData( "toggle", DrawRequest.Sticky )]
    public void DrawingAskedBehindAPendingHideOpensWithTheReopening( string action, DrawRequest expected )
    {
        using var daemon = new Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ) ) );

        daemon.Handle( new DrawRequested( action == "press" ? DrawAction.Press : DrawAction.Toggle ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );

        Assert.True( daemon.Controller.Passthrough );
        Assert.Equal( expected, daemon.Controller.State.Drawing.Requested );
    }

    [Fact]
    public void PassthroughTurnedOffBeforeTheFirstFrameRetiresItsPendingDrawing( )
    {
        using var daemon = new Daemon( );

        daemon.Handle( new DrawRequested( DrawAction.Toggle ) );
        daemon.Handle( new PassthroughRequested( ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );

        Assert.False( daemon.Controller.Passthrough );
        Assert.Equal( DrawRequest.Off, daemon.Controller.State.Drawing.Requested );
    }

    [Fact]
    public void AStrokeRequestWhileHiddenShowsPassingThroughArmedForOneStroke( )
    {
        using var daemon = new Daemon( );
        using var shortcuts = Shortcuts( daemon, generation: 5 );

        daemon.Handle( new ShortcutReceived( new( "draw-stroke", true, 5 ) ) );
        Assert.Equal( DrawRequest.OneStroke, daemon.Pending.Drawing );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );

        Assert.True( daemon.Controller.Passthrough );
        Assert.Equal( DrawRequest.OneStroke, daemon.Controller.State.Drawing.Requested );
    }

    /// <summary>
    /// A showing refused because Settings holds the overlay drops the drawing, command-line press and activation token it carried, so the
    /// next <c>--passthrough</c> showing opens passing through without drawing nobody asked for.
    /// </summary>
    [Theory]
    [InlineData( "toggle" )]
    [InlineData( "press" )]
    public void AShowingRefusedForABusyOverlayDropsWhatItCarried( string action )
    {
        using var daemon = new Daemon( );
        var operation = daemon.Controller.State.Operations.Admit( OperationSlot.Configurator, daemon.Controller.UiText.Operations );
        Assert.True( operation.Accepted );

        daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ), ActivationToken: "refused-showing" ) );
        daemon.Handle( new DrawRequested( action == "press" ? DrawAction.Press : DrawAction.Toggle, TimeProvider.System.GetTimestamp( ) ) );
        daemon.ApplyLifecycle( );

        Assert.Null( daemon.Overlay );
        Assert.Null( daemon.Pending.Drawing );
        Assert.Null( daemon.Pending.CliPress );
        Assert.Null( daemon.Pending.ActivationToken );

        Assert.True( daemon.Controller.State.Operations.Complete( operation.Id, out _ ) );
        daemon.Handle( new PassthroughRequested( ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );

        Assert.True( daemon.Controller.Passthrough );
        Assert.Equal( DrawRequest.Off, daemon.Controller.State.Drawing.Requested );
    }

    /// <summary>Global shortcuts that never contact a portal, their current generation set by hand.</summary>
    internal static Services.Shortcuts.GlobalShortcuts Shortcuts( Daemon daemon, long generation )
    {
        var shortcuts = new Services.Shortcuts.GlobalShortcuts( null, Path.Combine( Path.GetTempPath( ), "no-such-entry.desktop" ), _ => { }, _ => { },
            Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, Services.Shortcuts.ServiceText.English );

        typeof( Services.Shortcuts.GlobalShortcuts ).GetField( "_current", Flags )!.SetValue( shortcuts, generation );
        daemon.Desktop.Shortcuts = shortcuts;

        return shortcuts;
    }
}
