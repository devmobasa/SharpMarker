using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// A paced render that waited for its frame callback paints just before the next refresh, learnt from presentation feedback, and at once
/// whenever the refresh is unknown, variable, stale, reported on another clock, or too short for the painting. Times are nanoseconds.
/// </summary>
public sealed class RenderDeadlineTests
{
    /// <summary>A refresh reported at a thousand seconds.</summary>
    private const long Refreshed = 1_000_000_000_000;

    /// <summary>Sixty hertz.</summary>
    private const long Sixty = 16_666_667;

    private const long Millisecond = 1_000_000;

    [Fact]
    public void NothingIsHeldUntilTheRefreshIsKnown( )
    {
        var deadline = new RenderDeadline( );

        deadline.Called( Refreshed, waited: true, allowed: true );

        Assert.False( deadline.IsHeld( Refreshed ) );
        Assert.Null( deadline.Wait( Refreshed ) );
    }

    [Fact]
    public void AWaitedRenderIsHeldUntilJustBeforeTheNextRefresh( )
    {
        var deadline = Learnt( Sixty );

        deadline.Called( Refreshed + Millisecond, waited: true, allowed: true );

        // The next refresh is at 16.667 ms; the render paints 0.7 ms before it, and the owner loop sleeps exactly until then.
        Assert.Equal( 14_966_667, deadline.Wait( Refreshed + Millisecond ) );
        Assert.True( deadline.IsHeld( Refreshed + 15_766_667 ) );
        Assert.False( deadline.IsHeld( Refreshed + 15_766_668 ) );
    }

    [Fact]
    public void AHeldRenderKeepsTheLoopsWakeUntilAPaintReleasesIt( )
    {
        var deadline = Learnt( Sixty );
        deadline.Called( Refreshed + Millisecond, waited: true, allowed: true );

        // Due within the minimum hold, or already due: the loop that saw it held still wakes for it.
        Assert.Equal( 199_999, deadline.Wait( Refreshed + 15_766_668 ) );
        Assert.Equal( 0, deadline.Wait( Refreshed + 17_000_000 ) );

        Assert.Equal( Refreshed + Sixty, deadline.Release( ) );

        Assert.Null( deadline.Wait( Refreshed + 17_000_000 ) );
        Assert.Null( deadline.Release( ) );
    }

    [Fact]
    public void ALaterCallbackAimsAtTheRefreshAfterIt( )
    {
        var deadline = Learnt( Sixty );
        var called = Refreshed + 3 * Sixty + 2 * Millisecond;

        deadline.Called( called, waited: true, allowed: true );

        Assert.Equal( 13_966_667, deadline.Wait( called ) );
    }

    [Fact]
    public void ARenderThatDidNotWaitIsNotHeld( )
    {
        var deadline = Learnt( Sixty );

        deadline.Called( Refreshed + Millisecond, waited: false, allowed: true );

        Assert.False( deadline.IsHeld( Refreshed + Millisecond ) );
    }

    [Theory]
    [InlineData( false, Sixty, Refreshed, Refreshed + 1_000_000 )]
    [InlineData( true, 0, Refreshed, Refreshed + 1_000_000 )]
    [InlineData( true, Sixty, Refreshed - 200_000_000, Refreshed )]
    [InlineData( true, Sixty, Refreshed + 1_000_000_000, Refreshed )]
    public void AVariableRefreshAMissingPeriodOrAnotherClocksTimeHoldsNothing( bool vsync, long refresh, long presented, long now )
    {
        var deadline = new RenderDeadline( );
        deadline.Presented( presented, refresh, vsync, now );

        deadline.Called( now + Millisecond, waited: true, allowed: true );

        Assert.False( deadline.IsHeld( now + Millisecond ) );
    }

    [Fact]
    public void ARefreshLearntOverASecondAgoHoldsNothing( )
    {
        var deadline = Learnt( Sixty );
        var called = Refreshed + 1_100_000_000;

        deadline.Called( called, waited: true, allowed: true );

        Assert.False( deadline.IsHeld( called ) );
    }

    [Fact]
    public void SlowPaintingPaintsFurtherAheadOfTheRefreshAndFades( )
    {
        var deadline = Learnt( Sixty );

        deadline.Painted( 3_000_000 );
        deadline.Called( Refreshed + Millisecond, waited: true, allowed: true );

        Assert.Equal( 6_700_000, deadline.Lead );
        Assert.Equal( 8_966_667, deadline.Wait( Refreshed + Millisecond ) );

        deadline.Painted( 0 );

        Assert.Equal( 6_325_000, deadline.Lead );
    }

    [Fact]
    public void PaintingTooSlowForTheRefreshHoldsNothing( )
    {
        var deadline = Learnt( 4_166_667 );

        deadline.Painted( 2_000_000 );
        deadline.Called( Refreshed + 500_000, waited: true, allowed: true );

        Assert.False( deadline.IsHeld( Refreshed + 500_000 ) );
    }

    [Fact]
    public void AHoldUnderAMillisecondIsKeptSinceTheLoopWakesToTheNanosecond( )
    {
        var deadline = Learnt( 4_166_667 );

        deadline.Called( Refreshed + 2_500_000, waited: true, allowed: true );

        // The next refresh is at 4.167 ms, and the render paints 0.7 ms before it.
        Assert.Equal( 966_667, deadline.Wait( Refreshed + 2_500_000 ) );
    }

    [Fact]
    public void AHoldUnderAFifthOfAMillisecondIsNotWorthAWake( )
    {
        var deadline = Learnt( 4_166_667 );

        deadline.Called( Refreshed + 3_300_000, waited: true, allowed: true );

        Assert.False( deadline.IsHeld( Refreshed + 3_300_000 ) );
        Assert.Equal( new RenderDeadline.Tally( Held: 0, Missed: 0, Unknown: 0, Short: 1, Unpaced: 0 ),
            deadline.TakeTally( Refreshed + 3_300_000, closing: true ) );
    }

    [Fact]
    public void AHeldFrameThatMissesItsRefreshPaintsEarlierAndOneThatMakesItLater( )
    {
        var deadline = Learnt( Sixty );
        deadline.Called( Refreshed + Millisecond, waited: true, allowed: true );
        deadline.Committed( deadline.Release( ) );

        // Its callback comes a refresh late: it missed, and the margin grows by a quarter of a refresh.
        deadline.Called( Refreshed + 2 * Sixty + Millisecond, waited: true, allowed: true );

        Assert.Equal( 4_866_666, deadline.Lead );
        Assert.Equal( 10_800_001, deadline.Wait( Refreshed + 2 * Sixty + Millisecond ) );

        // This one makes its refresh, and the margin shrinks by a sixty-fourth of one.
        deadline.Committed( deadline.Release( ) );
        deadline.Called( Refreshed + 3 * Sixty + Millisecond, waited: true, allowed: true );

        Assert.Equal( 4_606_250, deadline.Lead );
    }

    [Fact]
    public void SamplingIsAskedForAgainAQuarterSecondAfterTheLastRequest( )
    {
        var deadline = new RenderDeadline( );
        Assert.True( deadline.WantsSample( Refreshed ) );

        deadline.Requested( Refreshed );

        Assert.False( deadline.WantsSample( Refreshed + 249_999_999 ) );
        Assert.True( deadline.WantsSample( Refreshed + 250_000_000 ) );
    }

    [Fact]
    public void ARenderThatMayNotWaitIsNotHeld( )
    {
        var deadline = Learnt( Sixty );

        deadline.Called( Refreshed + Millisecond, waited: true, allowed: false );

        Assert.False( deadline.IsHeld( Refreshed + Millisecond ) );
    }

    [Fact]
    public void WhatPacedRendersDidIsReportedOnceThirtySecondsHavePassed( )
    {
        var deadline = Learnt( Sixty );
        deadline.Called( Refreshed + Millisecond, waited: true, allowed: true );

        Assert.Null( deadline.TakeTally( Refreshed + 30_000_000_000, closing: false ) );
        Assert.Equal( new RenderDeadline.Tally( Held: 1, Missed: 0, Unknown: 0, Short: 0, Unpaced: 0 ),
            deadline.TakeTally( Refreshed + Millisecond + 30_000_000_000, closing: false ) );
        Assert.Null( deadline.TakeTally( Refreshed + Millisecond + 30_000_000_000, closing: true ) );
    }

    [Fact]
    public void WhyEachRenderWentAtTheCallbackIsCountedAndReportedWhenTheOverlayCloses( )
    {
        var deadline = Learnt( Sixty );

        // Held, and its callback comes a refresh late: it missed.
        deadline.Called( Refreshed + Millisecond, waited: true, allowed: true );
        deadline.Committed( deadline.Release( ) );
        deadline.Called( Refreshed + 2 * Sixty + Millisecond, waited: false, allowed: true );

        // Not allowed to wait, as while a capture hides the overlay.
        deadline.Called( Refreshed + 2 * Sixty + 2 * Millisecond, waited: true, allowed: false );

        // Painting too slow for the time left before the refresh.
        deadline.Painted( 16 * Millisecond );
        deadline.Called( Refreshed + 2 * Sixty + 3 * Millisecond, waited: true, allowed: true );

        // The refresh learnt is over a second old.
        deadline.Called( Refreshed + 2_000_000_000, waited: true, allowed: true );

        Assert.Equal( new RenderDeadline.Tally( Held: 1, Missed: 1, Unknown: 1, Short: 1, Unpaced: 1 ),
            deadline.TakeTally( Refreshed + 2_000_000_000, closing: true ) );
    }

    [Fact]
    public void NothingIsReportedWithoutARenderThatWaited( )
    {
        var deadline = Learnt( Sixty );

        deadline.Called( Refreshed + Millisecond, waited: false, allowed: true );

        Assert.Null( deadline.TakeTally( Refreshed + Millisecond, closing: true ) );
        Assert.Equal( Sixty, deadline.Refresh );
    }

    [Fact]
    public void OnlyAHeldRenderThatCommitsIsJudgedByItsCallback( )
    {
        var deadline = Learnt( Sixty );
        deadline.Called( Refreshed + Millisecond, waited: true, allowed: true );

        // The held paint found nothing to show, so it committed nothing; a later commit's callback says nothing about it.
        deadline.Release( );
        deadline.Committed( null );
        deadline.Called( Refreshed + 2 * Sixty + Millisecond, waited: false, allowed: true );

        Assert.Equal( RenderDeadline.SubmitNanoseconds, deadline.Lead );
        Assert.Equal( new RenderDeadline.Tally( Held: 1, Missed: 0, Unknown: 0, Short: 0, Unpaced: 0 ),
            deadline.TakeTally( Refreshed + 2 * Sixty + Millisecond, closing: true ) );
    }

    [Fact]
    public void MissesWidenTheMarginToHalfARefreshAtMost( )
    {
        var deadline = Learnt( Sixty );

        // Three held frames in a row, each shown a refresh late.
        for ( var frame = 0; frame < 3; frame++ )
        {
            deadline.Called( Refreshed + 2 * frame * Sixty + Millisecond, waited: true, allowed: true );
            deadline.Committed( deadline.Release( ) );
        }

        deadline.Called( Refreshed + 6 * Sixty + Millisecond, waited: false, allowed: true );

        Assert.Equal( 9_033_333, deadline.Lead );
    }

    [Fact]
    public void ARenderTooCloseToTheRefreshToHoldEasesTheMargin( )
    {
        var deadline = Learnt( Sixty );
        deadline.Called( Refreshed + Millisecond, waited: true, allowed: true );
        deadline.Committed( deadline.Release( ) );
        deadline.Called( Refreshed + 2 * Sixty + Millisecond, waited: false, allowed: true );

        Assert.Equal( 4_866_666, deadline.Lead );

        // The next refresh is at 50.000 ms and the render would paint at 45.133 ms: too close to hold, and no sign of a miss.
        deadline.Called( Refreshed + 45_000_000, waited: true, allowed: true );

        Assert.False( deadline.IsHeld( Refreshed + 45_000_000 ) );
        Assert.Equal( 4_606_250, deadline.Lead );
    }

    [Fact]
    public void MovingToAnotherOutputForgetsTheOldOnesRefresh( )
    {
        var deadline = Learnt( Sixty );
        deadline.Requested( Refreshed );
        deadline.Called( Refreshed + Millisecond, waited: true, allowed: true );

        deadline.Forget( );

        Assert.False( deadline.IsHeld( Refreshed + Millisecond ) );
        Assert.Null( deadline.Wait( Refreshed + Millisecond ) );
        Assert.True( deadline.WantsSample( Refreshed + 2 * Millisecond ) );

        deadline.Called( Refreshed + 2 * Millisecond, waited: true, allowed: true );

        Assert.False( deadline.IsHeld( Refreshed + 2 * Millisecond ) );
        Assert.Equal( new RenderDeadline.Tally( Held: 1, Missed: 0, Unknown: 1, Short: 0, Unpaced: 0 ),
            deadline.TakeTally( Refreshed + 2 * Millisecond, closing: true ) );
    }

    /// <summary>A deadline that learnt a refresh every <paramref name="refresh"/>, one of which was just now.</summary>
    private static RenderDeadline Learnt( long refresh )
    {
        var deadline = new RenderDeadline( );
        deadline.Presented( Refreshed, refresh, vsync: true, Refreshed );

        return deadline;
    }
}
