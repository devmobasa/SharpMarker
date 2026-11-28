using System.Diagnostics;
using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// The exclusive keyboard request of an overlay mapped again after a file dialog: it ends shortly after the overlay has
/// the keyboard focus, at the first input, and in any case at its time limit, so it can never keep the keyboard from a
/// window the person chose for longer than that limit.
/// </summary>
public sealed class DialogKeyboardClaimTests
{
    private const long Start = 1_000_000;

    private static readonly long Limit = Ticks( DialogKeyboardClaim.HoldLimit );

    private static readonly long Settle = Ticks( DialogKeyboardClaim.SettleTime );

    [Fact]
    public void TheClaimIsShortAndTheSettleTimeFitsInsideIt( )
    {
        Assert.InRange( DialogKeyboardClaim.HoldLimit, TimeSpan.FromMilliseconds( 1 ), TimeSpan.FromSeconds( 1 ) );
        Assert.InRange( DialogKeyboardClaim.SettleTime, TimeSpan.FromMilliseconds( 1 ), DialogKeyboardClaim.HoldLimit );
    }

    [Fact]
    public void WithoutADialogNothingIsClaimedAndNothingEndsIt( )
    {
        var claim = new DialogKeyboardClaim( );
        claim.OnKeyboardEnter( Start );
        Assert.Null( claim.Deadline );
        Assert.Equal( DialogKeyboardTransition.None, claim.OnInput( ) );
        Assert.Equal( DialogKeyboardTransition.None, claim.OnTick( long.MaxValue ) );
    }

    [Fact]
    public void TimeAloneEndsTheClaimExactlyAtItsLimitAndNotBefore( )
    {
        var claim = new DialogKeyboardClaim( );
        claim.Hold( Start );
        Assert.Equal( Start + Limit, claim.Deadline );
        Assert.Equal( DialogKeyboardTransition.None, claim.OnTick( Start ) );
        Assert.Equal( DialogKeyboardTransition.None, claim.OnTick( Start + Limit - 1 ) );
        Assert.Equal( DialogKeyboardTransition.ShareKeyboard, claim.OnTick( Start + Limit ) );
        Assert.Null( claim.Deadline );
    }

    [Fact]
    public void KeyboardFocusEndsTheClaimAfterTheSettleTimeSoTheClosingDialogCannotTakeTheKeyboard( )
    {
        var claim = new DialogKeyboardClaim( );
        claim.Hold( Start );
        var focused = Start + 3;
        claim.OnKeyboardEnter( focused );
        Assert.Equal( focused + Settle, claim.Deadline );
        Assert.Equal( DialogKeyboardTransition.None, claim.OnTick( focused + Settle - 1 ) );
        Assert.Equal( DialogKeyboardTransition.ShareKeyboard, claim.OnTick( focused + Settle ) );
    }

    [Fact]
    public void KeyboardFocusNeverExtendsTheClaimBeyondItsLimit( )
    {
        var claim = new DialogKeyboardClaim( );
        claim.Hold( Start );

        // Focus that arrives late, or again, keeps the earlier end.
        claim.OnKeyboardEnter( Start + Limit - 1 );
        claim.OnKeyboardEnter( Start + Limit );
        Assert.Equal( Start + Limit, claim.Deadline );
        Assert.Equal( DialogKeyboardTransition.ShareKeyboard, claim.OnTick( Start + Limit ) );
    }

    [Fact]
    public void InputEndsTheClaimAtOnceAndOnlyOnce( )
    {
        var claim = new DialogKeyboardClaim( );
        claim.Hold( Start );
        claim.OnKeyboardEnter( Start );
        Assert.Equal( DialogKeyboardTransition.ShareKeyboard, claim.OnInput( ) );
        Assert.Null( claim.Deadline );
        Assert.Equal( DialogKeyboardTransition.None, claim.OnInput( ) );
        Assert.Equal( DialogKeyboardTransition.None, claim.OnTick( long.MaxValue ) );
    }

    [Fact]
    public void AnotherDialogStartsItsOwnLimit( )
    {
        var claim = new DialogKeyboardClaim( );
        claim.Hold( Start );
        claim.Forget( );
        Assert.Null( claim.Deadline );
        Assert.Equal( DialogKeyboardTransition.None, claim.OnTick( Start + Limit ) );
        var later = Start + (Limit * 3);
        claim.Hold( later );
        Assert.Equal( DialogKeyboardTransition.None, claim.OnTick( later + Limit - 1 ) );
        Assert.Equal( DialogKeyboardTransition.ShareKeyboard, claim.OnTick( later + Limit ) );
    }

    private static long Ticks( TimeSpan duration ) => ( long ) (duration.TotalSeconds * Stopwatch.Frequency);
}
