using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The toolbar following the pointer across several monitors: after a rest of half a second, at once after a click there, never during a
/// press or while something holds it, and not after Next or Previous monitor until the pointer moves. Time is the fixture's clock.
/// </summary>
public sealed class MonitorPolicyFollowingTests
{
    private static readonly TimeSpan Rest = TimeSpan.FromMilliseconds( 500 );

    private static readonly TimeSpan Millisecond = TimeSpan.FromMilliseconds( 1 );

    [Fact]
    public void TheToolbarFollowsThePointerOnceItHasRestedOnAnotherMonitorForHalfASecond( )
    {
        var f = new MonitorPolicyFixture( );

        Assert.Null( Rested( f, f.B ) );
        Assert.Equal( Rest, f.Policy.FollowDelay );

        f.Clock.Advance( Rest - Millisecond );
        Assert.Null( Rested( f, f.B ) );
        Assert.Equal( Millisecond, f.Policy.FollowDelay );

        f.Clock.Advance( Millisecond );
        Assert.Equal( TimeSpan.Zero, f.Policy.FollowDelay );
        Assert.Same( f.B, Rested( f, f.B ) );
        Assert.Null( f.Policy.FollowDelay );
    }

    [Fact]
    public void ARestStartsAgainOnEachOtherMonitorAndEndsBackOnTheToolbarsMonitor( )
    {
        var f = new MonitorPolicyFixture( );
        Rested( f, f.B );
        f.Clock.Advance( Rest - Millisecond );

        Assert.Null( Rested( f, f.C ) );
        f.Clock.Advance( Millisecond );
        Assert.Null( Rested( f, f.C ) );
        Assert.Equal( Rest - Millisecond, f.Policy.FollowDelay );

        Assert.Null( Rested( f, f.A ) );
        Assert.Null( f.Policy.FollowDelay );

        Assert.Null( Rested( f, null ) );
        Assert.Null( f.Policy.FollowDelay );
    }

    [Fact]
    public void NothingFollowsDuringAPressAndAPressThatBeganOnAnotherMonitorBringsTheToolbarWhenReleasedThere( )
    {
        var f = new MonitorPolicyFixture( );
        Rested( f, f.B );

        Assert.Null( f.Policy.Follow( f.B, held: true, motions: 1, pressed: null ) );
        Assert.Null( f.Policy.FollowDelay );

        f.Clock.Advance( Rest );
        Assert.Null( f.Policy.Follow( f.B, held: true, motions: 1, pressed: null ) );

        Assert.Same( f.B, Rested( f, f.B ) );
    }

    [Fact]
    public void APressReleasedOnAnotherMonitorThanItBeganOnOnlyStartsARest( )
    {
        var f = new MonitorPolicyFixture( );

        Assert.Null( f.Policy.Follow( f.B, held: true, motions: 1, pressed: null ) );
        Assert.Null( Rested( f, f.C ) );
        Assert.Equal( Rest, f.Policy.FollowDelay );

        Assert.Null( f.Policy.Follow( f.A, held: true, motions: 1, pressed: null ) );
        Assert.Null( Rested( f, f.A ) );
        Assert.Null( Rested( f, f.B ) );
        Assert.Equal( Rest, f.Policy.FollowDelay );
    }

    [Fact]
    public void AClickThatWentNowhereOnAnotherMonitorBringsTheToolbarAtOnce( )
    {
        var f = new MonitorPolicyFixture( );
        Rested( f, f.B );

        Assert.Same( f.C, f.Policy.Follow( f.A, held: false, motions: 1, pressed: (f.C, true) ) );
        Assert.Null( f.Policy.FollowDelay );
        Assert.Null( f.Policy.Follow( f.A, held: false, motions: 1, pressed: (f.A, true) ) );
    }

    [Fact]
    public void APressElsewhereMovesNothingWhileSomethingTiesTheToolbarToItsMonitor( )
    {
        var f = new MonitorPolicyFixture( ) { IsOutputBusy = true };

        Assert.Null( f.Policy.Follow( f.A, held: false, motions: 1, pressed: (f.C, true) ) );
        Assert.Null( Rested( f, f.B ) );
        Assert.Null( f.Policy.FollowDelay );
    }

    /// <summary>A click, finger or pen tip there chooses the monitor and ends a zoom on the toolbar's; a pen only coming near does not.</summary>
    [Fact]
    public void WhileAZoomHoldsTheToolbarOnlyAPressThatTouchedBringsIt( )
    {
        var f = new MonitorPolicyFixture( );
        f.S.Move( 200, 120 ).Scroll( 3, Modifiers.Ctrl | Modifiers.Alt );
        Assert.True( f.S.App.IsZoomedOrFrozen );

        Assert.Null( f.Policy.Follow( f.A, held: false, motions: 1, pressed: (f.C, false) ) );
        Assert.Null( Rested( f, f.B ) );
        Assert.Null( f.Policy.FollowDelay );

        Assert.Same( f.C, f.Policy.Follow( f.A, held: false, motions: 1, pressed: (f.C, true) ) );
    }

    [Fact]
    public void APenThatOnlyComesNearAnotherMonitorBringsTheToolbarWhileNothingHoldsIt( )
    {
        var f = new MonitorPolicyFixture( );

        Assert.Same( f.C, f.Policy.Follow( f.A, held: false, motions: 1, pressed: (f.C, false) ) );
    }

    [Fact]
    public void TheToolbarStaysWhileAMenuIsOpenOrSomethingTiesIt( )
    {
        var f = new MonitorPolicyFixture( );
        f.S.Key( "Ctrl+K" );
        Assert.False( f.S.App.CanFollowPointer );

        Assert.Null( Rested( f, f.B ) );
        Assert.Null( f.Policy.FollowDelay );

        var busy = new MonitorPolicyFixture( ) { IsOutputBusy = true };
        Assert.Null( Rested( busy, busy.B ) );
        busy.Clock.Advance( Rest );
        Assert.Null( Rested( busy, busy.B ) );
        Assert.Null( busy.Policy.FollowDelay );
    }

    [Fact]
    public void AfterNextOrPreviousMonitorTheToolbarStaysUntilThePointerMoves( )
    {
        var f = new MonitorPolicyFixture( );
        f.Policy.KeepUntilPointerMoves( 1 );

        Assert.Null( Rested( f, f.B ) );
        Assert.Null( f.Policy.FollowDelay );

        Assert.Null( f.Policy.Follow( f.B, held: false, motions: 2, pressed: null ) );
        Assert.Equal( Rest, f.Policy.FollowDelay );
    }

    [Fact]
    public void WhileThePointerPresentsTheToolbarFollowsItAtOnce( )
    {
        var initial = Session.Create( );
        var f = new MonitorPolicyFixture( initial with { Tools = initial.Tools with { CurrentTool = Tool.Laser } } );
        Assert.True( f.S.App.PresentsWithPointer );

        Assert.Same( f.B, Rested( f, f.B ) );
    }

    [Fact]
    public void AMonitorThatNoLongerTakesPartForgetsARestOnIt( )
    {
        var f = new MonitorPolicyFixture( );
        Rested( f, f.C );

        f.Policy.Leave( f.B );
        Assert.Equal( Rest, f.Policy.FollowDelay );

        f.Policy.Leave( f.C );
        Assert.Null( f.Policy.FollowDelay );
    }

    /// <summary>
    /// The toolbar's monitor goes away while the pointer rests on another, and the toolbar moves there as the monitor departs, not by
    /// following. The rest is over: left behind with no other monitor to follow to, its deadline would reach zero and stay there.
    /// </summary>
    [Fact]
    public void AToolbarMovedToTheMonitorThePointerRestsOnEndsTheRest( )
    {
        var f = new MonitorPolicyFixture( );
        Rested( f, f.B );

        f.Policy.MoveToolbarTo( f.B );
        f.Policy.Leave( f.A );
        f.Policy.Leave( f.C );
        f.Clock.Advance( Rest );

        Assert.Null( f.Policy.FollowDelay );
    }

    [Fact]
    public void AToolbarMovedElsewhereKeepsARestOnAnotherMonitor( )
    {
        var f = new MonitorPolicyFixture( );
        Rested( f, f.C );

        f.Policy.MoveToolbarTo( f.B );

        Assert.Equal( Rest, f.Policy.FollowDelay );
    }

    [Fact]
    public void NextAndPreviousMonitorGoLeftToRightThenDownAndAround( )
    {
        var f = new MonitorPolicyFixture( );

        Assert.Same( f.B, f.Policy.Beside( next: true ) );
        Assert.Same( f.C, f.Policy.Beside( next: false ) );

        f.C.Origin = new( 0, 240 );

        Assert.Same( f.C, f.Policy.Beside( next: true ) );
        Assert.Same( f.B, f.Policy.Beside( next: false ) );

        f.Policy.MoveToolbarTo( f.B );

        Assert.Same( f.A, f.Policy.Beside( next: true ) );
    }

    /// <summary>One turn with the pointer resting on <paramref name="pointed"/>, no button held, and no press elsewhere.</summary>
    private static StandInHost? Rested( MonitorPolicyFixture f, StandInHost? pointed ) =>
        f.Policy.Follow( pointed, held: false, motions: 1, pressed: null );
}
