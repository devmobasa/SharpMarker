using SharpMarker.Foundation;
using SharpMarker.TestSupport;

namespace SharpMarker.Foundation.Tests;

public sealed class DeadlineTests
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds( 5 );

    [Fact]
    public void TheBudgetEndsTheTokenWhenTheClockReachesIt( )
    {
        var clock = ManualClock( );
        using var deadline = Deadline.Start( Budget, clock, CancellationToken.None );

        clock.Advance( TimeSpan.FromSeconds( 4 ) );
        Assert.False( deadline.Token.IsCancellationRequested );
        Assert.False( deadline.HasExpired );

        clock.Advance( TimeSpan.FromSeconds( 1 ) );
        Assert.True( deadline.Token.IsCancellationRequested );
        Assert.True( deadline.HasExpired );
    }

    [Fact]
    public void ACallersCancelEndsTheTokenWithoutExpiring( )
    {
        var clock = ManualClock( );
        using var caller = new CancellationTokenSource( );
        using var deadline = Deadline.Start( Budget, clock, caller.Token );

        caller.Cancel( );

        Assert.True( deadline.Token.IsCancellationRequested );
        Assert.False( deadline.HasExpired );
    }

    [Fact]
    public void ACallerWhoCancelsAfterTheBudgetEndedMakesItACancel( )
    {
        var clock = ManualClock( );
        using var caller = new CancellationTokenSource( );
        using var deadline = Deadline.Start( Budget, clock, caller.Token );

        clock.Advance( Budget );
        caller.Cancel( );

        Assert.False( deadline.HasExpired );
    }

    [Fact]
    public void ARestartCountsTheBudgetFromNowOnTheSameClock( )
    {
        var clock = ManualClock( );
        using var deadline = Deadline.Start( Budget, clock, CancellationToken.None );

        clock.Advance( TimeSpan.FromSeconds( 4 ) );
        deadline.Restart( Budget );
        clock.Advance( TimeSpan.FromSeconds( 4 ) );
        Assert.False( deadline.HasExpired );

        clock.Advance( TimeSpan.FromSeconds( 1 ) );
        Assert.True( deadline.HasExpired );
    }

    // A process reports ready while its old end is already due in the same advance. The manual clock fires due timers in the order they
    // were made, so the progress timer, made first, restarts the budget before the deadline's own call, already due, runs: the restart wins.
    [Fact]
    public void ARestartIsNotLostToAnEndThatWasAlreadyDue( )
    {
        var clock = ManualClock( );
        Deadline? started = null;
        using var ready = clock.CreateTimer( _ => started!.Restart( Budget ), null, TimeSpan.FromSeconds( 4 ), Timeout.InfiniteTimeSpan );
        using var deadline = Deadline.Start( Budget, clock, CancellationToken.None );
        started = deadline;

        clock.Advance( TimeSpan.FromSeconds( 6 ) );
        Assert.False( deadline.Token.IsCancellationRequested );
        Assert.False( deadline.HasExpired );

        clock.Advance( Budget );
        Assert.True( deadline.HasExpired );
    }

    [Fact]
    public void AnEndedBudgetStaysEndedAfterARestart( )
    {
        var clock = ManualClock( );
        using var deadline = Deadline.Start( Budget, clock, CancellationToken.None );

        clock.Advance( Budget );
        deadline.Restart( Budget );

        Assert.True( deadline.HasExpired );
    }

    [Fact]
    public void ADisposedDeadlineIgnoresItsTimerAndARestart( )
    {
        var clock = ManualClock( );
        var deadline = Deadline.Start( Budget, clock, CancellationToken.None );

        deadline.Dispose( );
        deadline.Restart( Budget );
        clock.Advance( Budget * 2 );
        deadline.Dispose( );
    }

    [Fact]
    public void ABudgetNeedsAClockAndATimerThatCanTakeIt( )
    {
        Assert.Throws<ArgumentNullException>( ( ) => Deadline.Start( Budget, null!, CancellationToken.None ) );
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => Deadline.Start( TimeSpan.FromSeconds( -1 ), ManualClock( ), CancellationToken.None ) );
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => Deadline.Start( TimeSpan.FromDays( 60 ), ManualClock( ), CancellationToken.None ) );
    }

    // A refused restart used to have changed the budget already, and a later timer call then failed on the thread pool.
    [Fact]
    public void ARefusedRestartLeavesTheBudgetAsItWas( )
    {
        var clock = ManualClock( );
        using var deadline = Deadline.Start( Budget, clock, CancellationToken.None );

        Assert.Throws<ArgumentOutOfRangeException>( ( ) => deadline.Restart( TimeSpan.FromDays( 60 ) ) );
        clock.Advance( Budget );

        Assert.True( deadline.HasExpired );
    }

    // The token is cancelled outside the deadline's lock: a registration that waits for another thread to restart it does not deadlock.
    [Fact]
    public void ARegistrationOnTheTokenMayUseTheDeadlineFromAnotherThread( )
    {
        var clock = ManualClock( );
        using var deadline = Deadline.Start( Budget, clock, CancellationToken.None );
        var finished = false;
        using var registration = deadline.Token.Register( ( ) => finished = Task
            .Run( ( ) => deadline.Restart( Budget ) )
            .Wait( TimeSpan.FromSeconds( 2 ) ) );

        clock.Advance( Budget );

        Assert.True( finished );
        Assert.True( deadline.HasExpired );
    }

    // The timer's call used to reach a timer field the constructor had not yet set, on the thread pool.
    [Fact]
    public void AVeryShortBudgetOnTheSystemClockEnds( )
    {
        using var deadline = Deadline.Start( TimeSpan.FromTicks( 9_999 ), TimeProvider.System, CancellationToken.None );

        Assert.True( deadline.Token.WaitHandle.WaitOne( TimeSpan.FromSeconds( 5 ) ) );
        Assert.True( deadline.HasExpired );
    }

    // The default manual clock keeps its timestamp still and runs its timers on the system clock; a budget ends on its timer.
    [Fact]
    public void TheDefaultManualClockEndsABudgetOnItsTimer( )
    {
        using var deadline = Deadline.Start( TimeSpan.FromMilliseconds( 30 ), new ManualTimeProvider( ), CancellationToken.None );

        Assert.True( deadline.Token.WaitHandle.WaitOne( TimeSpan.FromSeconds( 5 ) ) );
        Assert.True( deadline.HasExpired );
    }

    [Fact]
    public void AZeroBudgetEndsAtOnceAndAnInfiniteOneNever( )
    {
        var clock = ManualClock( );
        using var zero = Deadline.Start( TimeSpan.Zero, clock, CancellationToken.None );
        using var infinite = Deadline.Start( Timeout.InfiniteTimeSpan, clock, CancellationToken.None );

        Assert.True( zero.HasExpired );

        clock.Advance( TimeSpan.FromDays( 365 ) );
        Assert.False( infinite.Token.IsCancellationRequested );
    }

    [Fact]
    public void ARestartAfterTheCallerCancelledStartsNoTimer( )
    {
        var clock = ManualClock( );
        using var caller = new CancellationTokenSource( );
        using var deadline = Deadline.Start( Budget, clock, caller.Token );
        caller.Cancel( );
        var timers = clock.Timers;

        deadline.Restart( Budget );

        Assert.Equal( timers, clock.Timers );
        Assert.False( deadline.HasExpired );
    }

    [Fact]
    public void ACallFromAReplacedTimerThatWasAlreadyOnItsWayDoesNothing( )
    {
        var clock = new HeldTimerClock( );
        using var deadline = Deadline.Start( Budget, clock, CancellationToken.None );

        deadline.Restart( Budget );
        clock.Timers[0].Deliver( );
        Assert.False( deadline.Token.IsCancellationRequested );

        clock.Timers[1].Deliver( );
        Assert.True( deadline.HasExpired );
    }

    [Fact]
    public void AClockThatCannotMakeATimerLeavesTheBudgetAsItWas( )
    {
        var clock = new HeldTimerClock( );
        using var deadline = Deadline.Start( Budget, clock, CancellationToken.None );
        clock.Refuses = true;

        Assert.Throws<InvalidOperationException>( ( ) => deadline.Restart( Budget ) );
        Assert.False( clock.Timers[0].Disposed );

        clock.Timers[0].Deliver( );
        Assert.True( deadline.HasExpired );
    }

    [Fact]
    public void AnEndedBudgetLetsGoOfItsTimer( )
    {
        var clock = new HeldTimerClock( );
        using var deadline = Deadline.Start( Budget, clock, CancellationToken.None );

        clock.Timers[0].Deliver( );

        Assert.True( clock.Timers[0].Disposed );
    }

    private static ManualTimeProvider ManualClock( ) => new( timers: ManualTimeProvider.TimerScheduling.Manual );
}
