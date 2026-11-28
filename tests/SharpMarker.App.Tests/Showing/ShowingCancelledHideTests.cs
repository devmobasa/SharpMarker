using SharpMarker.App;
using SharpMarker.Config;

namespace SharpMarker.App.Tests;

/// <summary>
/// A toggle that hides the open overlay, or an exit, and a show drained in the same step cancel each other: the overlay goes on as it was;
/// a toggle after an exit agrees with it. The opening does not run again, so it stays finished, and App failures still toast rather than
/// waiting for a showing that never opens.
/// </summary>
[Collection( "Native overlay" )]
public sealed class ShowingCancelledHideTests
{
    [Fact]
    public void AShowThatCancelsAHideKeepsTheOpeningFinished( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        Assert.True( daemon.Showing.OpeningFinished );
        var first = daemon.Overlay;

        daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ) ) );
        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycle( );

        Assert.Same( first, daemon.Overlay );
        Assert.True( daemon.Showing.OpeningFinished );
    }

    /// <summary>A show drained in the same step as an exit cancels the exit, as it cancels a hide: the overlay goes on as it was.</summary>
    [Fact]
    public void AShowRightAfterAnExitInTheSameStepCancelsTheExit( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        var first = daemon.Overlay;

        daemon.Dispatch( new Exit( "test" ) );
        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycle( );

        Assert.Same( first, daemon.Overlay );
        Assert.True( daemon.Showing.OpeningFinished );
    }

    /// <summary>
    /// A toggle right after an exit agrees with the hide under way: unlike a show, it does not cancel the exit, and the overlay hides.
    /// </summary>
    [Fact]
    public void AToggleRightAfterAnExitInTheSameStepStillHides( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );

        daemon.Dispatch( new Exit( "test" ) );
        daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ) ) );
        daemon.ApplyLifecycle( );

        Assert.Null( daemon.Overlay );
    }

    /// <summary>
    /// A command right after an exit that ended a show still queued, before any overlay was made: the command's show cancels the exit, and
    /// the command waits for that showing instead of being refused as busy.
    /// </summary>
    [Fact]
    public void ACommandRightAfterAnExitOfAQueuedShowQueuesForTheShow( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        daemon.Handle( new ShowRequested( ) );
        daemon.Dispatch( new Exit( "test" ) );

        daemon.Handle( new CommandRequested( CommandNames.ToggleWhiteboard ) );

        Assert.Equal( DaemonAction.Show, daemon.QueuedAction );
        Assert.Equal( CommandNames.ToggleWhiteboard, Assert.Single( daemon.Pending.Commands ).Name );
    }
}
