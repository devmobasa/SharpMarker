using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A toolbar kept on one monitor: the showing starts there, the pointer and clicks elsewhere move nothing except onto another page, and the
/// monitor that keeps the toolbar takes it back once it has come back and shown a frame. Time is the fixture's clock.
/// </summary>
public sealed class MonitorPolicyPinningTests
{
    private static readonly TimeSpan Rest = TimeSpan.FromMilliseconds( 500 );

    private readonly Scene _kept = Scene.Create( "Kept" );

    [Fact]
    public void AShowingStartsOnTheMonitorThatKeepsTheToolbarElseTheOneAskedForElseTheFirstTakingPart( )
    {
        var pinned = new MonitorPolicyFixture( pinned: "C" );
        var free = new MonitorPolicyFixture( );

        Assert.Equal( 3u, pinned.Policy.StartingOutput( [1, 2, 3], 1 ) );
        Assert.Equal( 2u, pinned.Policy.StartingOutput( [1, 2], 2 ) );
        Assert.Equal( 2u, free.Policy.StartingOutput( [1, 2, 3], 2 ) );
        Assert.Equal( 1u, free.Policy.StartingOutput( [1, 2, 3], 9 ) );
        Assert.Equal( 1u, free.Policy.StartingOutput( [1, 2, 3], null ) );
    }

    /// <summary>The seat keeps the toolbar, so a finger or pen elsewhere draws there, while a monitor taking part keeps it or it is zoomed.</summary>
    [Fact]
    public void TheToolbarStaysWhileAMonitorTakingPartKeepsItOrItsOwnMonitorIsZoomedOrFrozen( )
    {
        var free = new MonitorPolicyFixture( );
        Assert.False( free.Policy.KeepsToolbar );

        free.S.Move( 200, 120 ).Scroll( 3, Modifiers.Ctrl | Modifiers.Alt );
        Assert.True( free.Policy.KeepsToolbar );

        var pinned = new MonitorPolicyFixture( pinned: "B" );
        Assert.True( pinned.Policy.KeepsToolbar );

        pinned.Policy.Leave( pinned.B );
        Assert.False( pinned.Policy.KeepsToolbar );
    }

    [Fact]
    public void WhileAMonitorKeepsTheToolbarNeitherARestNorAClickElsewhereMovesIt( )
    {
        var f = new MonitorPolicyFixture( pinned: "A" );

        Assert.Null( Rested( f, f.B ) );
        f.Clock.Advance( Rest );
        Assert.Null( Rested( f, f.B ) );
        Assert.Null( f.Policy.FollowDelay );

        Assert.Null( f.Policy.Follow( f.A, held: false, motions: 1, pressed: (f.C, true) ) );
        Assert.Null( f.Policy.Follow( f.B, held: true, motions: 1, pressed: null ) );
        Assert.Null( Rested( f, f.B ) );
    }

    /// <summary>A monitor showing a page of its own could not be drawn on at all otherwise, so a press that touched there brings the toolbar.</summary>
    [Fact]
    public void APressThatTouchedAnotherMonitorShowingAPageOfItsOwnBringsTheKeptToolbar( )
    {
        var f = new MonitorPolicyFixture( MonitorPolicyFixture.WithPages( _kept ), pinned: "A" ) { PagePerMonitor = true };
        f.S.App.BindView( "B", _kept.Id );

        Assert.Null( f.Policy.Follow( f.A, held: false, motions: 1, pressed: (f.C, true) ) );
        Assert.Null( f.Policy.Follow( f.A, held: false, motions: 1, pressed: (f.B, false) ) );
        Assert.Same( f.B, f.Policy.Follow( f.A, held: false, motions: 1, pressed: (f.B, true) ) );

        f.IsOutputBusy = true;
        Assert.Null( f.Policy.Follow( f.A, held: false, motions: 1, pressed: (f.B, true) ) );
    }

    [Fact]
    public void TheMonitorThatKeepsTheToolbarTakesItBackOnceItHasJoinedAgainAndShownAFrame( )
    {
        var f = new MonitorPolicyFixture( pinned: "C" );
        Assert.Null( Rested( f, f.A ) );

        f.Policy.ReturnWhenPinned( 2 );
        Assert.Null( Rested( f, f.A ) );

        f.Policy.ReturnWhenPinned( 3 );
        f.C.Mapped = false;
        Assert.Null( Rested( f, f.A ) );

        f.C.Mapped = true;
        Assert.Same( f.C, Rested( f, f.A ) );

        Assert.Null( Rested( f, f.A ) );
    }

    [Fact]
    public void TheReturnWaitsUntilNothingTiesTheToolbarAndTheControllerLetsItFollow( )
    {
        var busy = Returning( );
        busy.IsOutputBusy = true;
        Assert.Null( Rested( busy, busy.A ) );

        busy.IsOutputBusy = false;
        Assert.Same( busy.C, Rested( busy, busy.A ) );

        var menu = Returning( );
        menu.S.Key( "Ctrl+K" );
        Assert.Null( Rested( menu, menu.A ) );

        var zoomed = Returning( );
        zoomed.S.Move( 200, 120 ).Scroll( 3, Modifiers.Ctrl | Modifiers.Alt );
        Assert.Null( Rested( zoomed, zoomed.A ) );
    }

    /// <summary>Next monitor bringing the toolbar to the monitor that keeps it, while the return waited, is that return: Next monitor away stays.</summary>
    [Fact]
    public void ReachingTheMonitorThatKeepsTheToolbarByNextMonitorEndsTheReturnThatWaited( )
    {
        var f = Returning( );
        f.IsOutputBusy = true;
        Assert.Null( Rested( f, f.A ) );

        f.IsOutputBusy = false;
        f.Policy.MoveToolbarTo( f.C );
        Assert.Null( Rested( f, f.C ) );

        f.Policy.MoveToolbarTo( f.A );
        Assert.Null( Rested( f, f.A ) );
    }

    /// <summary>A turn in which a monitor keeps the toolbar forgets a rest elsewhere and the other monitor a held press began on.</summary>
    [Fact]
    public void AMonitorThatKeepsTheToolbarForgetsARestAndARememberedPress( )
    {
        var rest = new MonitorPolicyFixture( );
        Rested( rest, rest.C );
        rest.Clock.Advance( Rest - TimeSpan.FromMilliseconds( 1 ) );
        PinnedTurn( rest );

        rest.Clock.Advance( TimeSpan.FromMilliseconds( 1 ) );
        Assert.Null( Rested( rest, rest.C ) );
        Assert.Equal( Rest, rest.Policy.FollowDelay );

        var press = new MonitorPolicyFixture( );
        press.Policy.Follow( press.B, held: true, motions: 1, pressed: null );
        PinnedTurn( press );

        Assert.Null( Rested( press, press.B ) );
        Assert.Equal( Rest, press.Policy.FollowDelay );
    }

    /// <summary>One turn while A keeps the toolbar, then the arrangement lets it follow the pointer again.</summary>
    private static void PinnedTurn( MonitorPolicyFixture f )
    {
        f.Policy.TakeArrangement( new( [new( 1, "A" ), new( 2, "B" ), new( 3, "C" )] ) { ToolbarRole = "A" } );
        Assert.Null( Rested( f, f.B ) );

        f.Policy.TakeArrangement( new( [new( 1, "A" ), new( 2, "B" ), new( 3, "C" )] ) );
    }

    /// <summary>The toolbar is on A while C, which keeps it, has just joined the showing again.</summary>
    private static MonitorPolicyFixture Returning( )
    {
        var f = new MonitorPolicyFixture( pinned: "C" );
        f.Policy.ReturnWhenPinned( 3 );

        return f;
    }

    /// <summary>One turn with the pointer resting on <paramref name="pointed"/>, no button held, and no press elsewhere.</summary>
    private static StandInHost? Rested( MonitorPolicyFixture f, StandInHost? pointed ) =>
        f.Policy.Follow( pointed, held: false, motions: 1, pressed: null );
}
