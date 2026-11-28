using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A turn's frames are absolute deadlines on 16 ms steps from its start, its last at its end, and each stays due until a tick takes it;
/// a snapped or stopped turn wants none, and its easing runs from 0 toward 1 until its duration has passed.
/// </summary>
public sealed class TweenTests
{
    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds( 40 );

    [Fact]
    public void ItsFramesStepFromItsStartAndStayDueUntilATickTakesThem( )
    {
        var time = new ManualTimeProvider( );
        var clock = new InteractionClock( time );
        var start = clock.Timestamp;
        var tween = new Tween( clock );

        tween.Turn( start, snapped: false );

        Assert.Equal( clock.After( start, TimeSpan.FromMilliseconds( 16 ) ), tween.Due );

        tween.Tick( clock.After( start, TimeSpan.FromMilliseconds( 10 ) ), Duration );

        Assert.Equal( clock.After( start, TimeSpan.FromMilliseconds( 16 ) ), tween.Due );

        tween.Tick( clock.After( start, TimeSpan.FromMilliseconds( 20 ) ), Duration );

        Assert.Equal( clock.After( start, TimeSpan.FromMilliseconds( 32 ) ), tween.Due );

        tween.Tick( clock.After( start, TimeSpan.FromMilliseconds( 33 ) ), Duration );

        Assert.Equal( clock.After( start, Duration ), tween.Due );

        tween.Tick( clock.After( start, Duration ), Duration );

        Assert.Null( tween.Due );
    }

    [Fact]
    public void ASnappedOrStoppedTurnWantsNoFrame( )
    {
        var clock = new InteractionClock( new ManualTimeProvider( ) );
        var tween = new Tween( clock );

        tween.Turn( clock.Timestamp, snapped: true );

        Assert.Null( tween.Due );

        tween.Turn( clock.Timestamp, snapped: false );
        tween.Stop( );

        Assert.Null( tween.Due );
    }

    [Fact]
    public void ItEasesOutUntilItsDurationHasPassed( )
    {
        var clock = new InteractionClock( new ManualTimeProvider( ) );
        var start = clock.Timestamp;
        var tween = new Tween( clock );

        tween.Turn( start, snapped: false );

        Assert.Equal( 0, tween.Eased( start, Duration ) );
        Assert.Equal( 0.875f, tween.Eased( clock.After( start, TimeSpan.FromMilliseconds( 20 ) ), Duration ) );
        Assert.Null( tween.Eased( clock.After( start, Duration ), Duration ) );
    }
}
