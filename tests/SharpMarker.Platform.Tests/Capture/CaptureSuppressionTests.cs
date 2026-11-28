using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

public sealed class CaptureSuppressionTests
{
    [Fact]
    public void AbandoningAnUnsubmittedAcquisitionAcknowledgesCancellationOnce( )
    {
        var starts = new List<CaptureBarrier>( );
        var gate = new CaptureSuppression( TimeProvider.System );
        gate.Begin( new( 1 ), starts.Add );
        gate.Abandon( );
        gate.Abandon( );
        Assert.Equal( [CaptureBarrier.Canceled], starts );
        Assert.False( gate.Suppressed );
    }

    [Fact]
    public void StartsOnlyAfterTheTransparentFrameAndCanceledWorkKeepsItsOwner( )
    {
        var starts = new List<CaptureBarrier>( );
        var gate = new CaptureSuppression( TimeProvider.System );
        Assert.True( gate.Begin( new( 1 ), starts.Add ) );
        Assert.Empty( starts );
        Assert.True( gate.Suppressed );
        Assert.True( gate.WaitingForFrame );
        gate.Submitted( new( 1 ), false );
        gate.FrameCallback( new( 1 ) );
        gate.FrameCallback( new( 1 ) );
        Assert.Equal( [CaptureBarrier.FrameCallback], starts );
        gate.Cancel( new( 1 ) );
        Assert.True( gate.Suppressed );
        Assert.False( gate.Begin( new( 2 ), starts.Add ) );
        Assert.False( gate.Complete( new( 99 ) ) );
        Assert.True( gate.Suppressed );
        Assert.True( gate.Complete( new( 1 ) ) );
        Assert.False( gate.Suppressed );
        Assert.True( gate.Begin( new( 2 ), starts.Add ) );
    }

    [Fact]
    public void CancellationBeforePresentationIsDeliveredWithoutStartingAcquisition( )
    {
        var starts = new List<CaptureBarrier>( );
        var gate = new CaptureSuppression( TimeProvider.System );
        gate.Begin( new( 1 ), starts.Add );
        gate.Submitted( new( 1 ), true );
        gate.Cancel( new( 1 ) );
        gate.Feedback( new( 1 ), true );
        Assert.Equal( [CaptureBarrier.Canceled], starts );
        Assert.True( gate.Suppressed );
    }

    [Fact]
    public void DeadlineRestoresPixelsWithoutReleasingTheWorkerOwnership( )
    {
        var clock = new ManualTimeProvider( timestamp: 0, frequency: TimeSpan.TicksPerSecond, systemTime: new( Timestamp: false ) );
        var gate = new CaptureSuppression( clock );
        gate.Begin( new( 1 ), _ => { } );

        gate.Submitted( new( 1 ), true );
        clock.Timestamp = TimeSpan.FromMilliseconds( 1499 ).Ticks;
        Assert.False( gate.Tick( ) );
        Assert.True( gate.Suppressed );
        clock.Timestamp = TimeSpan.FromMilliseconds( 1500 ).Ticks;
        Assert.True( gate.Tick( ) );
        Assert.False( gate.Suppressed );
        Assert.False( gate.HoldsFrames );
        Assert.False( gate.Begin( new( 2 ), _ => { } ) );

        Assert.True( gate.Complete( new( 1 ) ) );
    }

    [Fact]
    public void ALateFrameCallbackOrFeedbackCannotStartTheNextOwnersCapture( )
    {
        var clock = new ManualTimeProvider( timestamp: 0, frequency: TimeSpan.TicksPerSecond, systemTime: new( Timestamp: false ) );
        var starts = new List<CaptureBarrier>( );
        var gate = new CaptureSuppression( clock );
        gate.Begin( new( 1 ), starts.Add );
        gate.Submitted( new( 1 ), true );
        clock.Timestamp = TimeSpan.FromSeconds( 2 ).Ticks;
        gate.Tick( );
        gate.Complete( new( 1 ) );
        gate.Begin( new( 2 ), starts.Add );
        gate.Submitted( new( 2 ), false );
        gate.FrameCallback( new( 1 ) );
        gate.Feedback( new( 1 ), true );
        Assert.Equal( [CaptureBarrier.Canceled], starts );
        gate.FrameCallback( new( 2 ) );
        Assert.Equal( [CaptureBarrier.Canceled, CaptureBarrier.FrameCallback], starts );
    }

    [Fact]
    public void AnAcquiringWorkerKeepsPixelsSuppressedPastTheConfirmationDeadline( )
    {
        var clock = new ManualTimeProvider( timestamp: 0, frequency: TimeSpan.TicksPerSecond, systemTime: new( Timestamp: false ) );
        var gate = new CaptureSuppression( clock );
        gate.Begin( new( 1 ), _ => { } );

        gate.Submitted( new( 1 ), false );
        gate.FrameCallback( new( 1 ) );
        clock.Timestamp = TimeSpan.FromSeconds( 3 ).Ticks;
        Assert.False( gate.Tick( ) );
        Assert.True( gate.Suppressed );
        Assert.True( gate.HoldsFrames );
        gate.Cancel( new( 1 ) );
        Assert.True( gate.Suppressed );
        gate.Complete( new( 1 ) );
        Assert.False( gate.Suppressed );
    }

    /// <summary>Presented feedback proves the transparent frame is on screen, so it starts at once, whether or not the callback came.</summary>
    [Fact]
    public void PresentedFeedbackStartsTheAcquisitionAndTheCallbackAddsNothing( )
    {
        var starts = new List<CaptureBarrier>( );
        var gate = new CaptureSuppression( TimeProvider.System );
        gate.Begin( new( 1 ), starts.Add );
        gate.Submitted( new( 1 ), true );
        gate.Feedback( new( 1 ), true );
        gate.FrameCallback( new( 1 ) );
        Assert.Equal( [CaptureBarrier.Presented], starts );
    }

    /// <summary>A frame callback is only a drawing hint: with feedback due it waits for it, but only so long.</summary>
    [Fact]
    public void ACallbackWaitsForDueFeedbackAndStartsWithoutItOnceTheWaitEnds( )
    {
        var clock = new ManualTimeProvider( timestamp: 0, frequency: TimeSpan.TicksPerSecond, systemTime: new( Timestamp: false ) );
        var starts = new List<CaptureBarrier>( );
        var gate = new CaptureSuppression( clock );
        gate.Begin( new( 1 ), starts.Add );
        gate.Submitted( new( 1 ), true );
        clock.Timestamp = TimeSpan.FromMilliseconds( 10 ).Ticks;
        gate.FrameCallback( new( 1 ) );
        Assert.Empty( starts );
        Assert.Equal( CaptureSuppression.FeedbackWait, gate.NextDelay );
        clock.Timestamp = TimeSpan.FromMilliseconds( 109 ).Ticks;
        Assert.False( gate.Tick( ) );
        Assert.Empty( starts );
        clock.Timestamp = TimeSpan.FromMilliseconds( 110 ).Ticks;
        Assert.False( gate.Tick( ) );
        Assert.Equal( [CaptureBarrier.FrameCallback], starts );
        Assert.True( gate.Suppressed );
        gate.Feedback( new( 1 ), true );
        Assert.Equal( [CaptureBarrier.FrameCallback], starts );
    }

    /// <summary>Discarded feedback proves nothing either way, so the frame callback decides, before or after it.</summary>
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void DiscardedFeedbackLeavesTheStartToTheFrameCallback( bool callbackFirst )
    {
        var starts = new List<CaptureBarrier>( );
        var gate = new CaptureSuppression( TimeProvider.System );
        gate.Begin( new( 1 ), starts.Add );
        gate.Submitted( new( 1 ), true );
        if ( callbackFirst )
        {
            gate.FrameCallback( new( 1 ) );
        }

        gate.Feedback( new( 1 ), false );
        if ( callbackFirst )
        {
            Assert.Equal( [CaptureBarrier.FrameCallback], starts );
        }
        else
        {
            Assert.Empty( starts );
        }

        gate.FrameCallback( new( 1 ) );
        Assert.Equal( [CaptureBarrier.FrameCallback], starts );
    }

    /// <summary>
    /// Once the transparent frame is committed the overlay holds it until restore: nothing else is committed, so no second transparent
    /// frame's callback can stand between the acquisition and the restored frame.
    /// </summary>
    [Fact]
    public void FramesAreHeldFromTheTransparentCommitUntilRestore( )
    {
        var gate = new CaptureSuppression( TimeProvider.System );
        gate.Begin( new( 1 ), _ => { } );

        Assert.True( gate.Suppressed );
        Assert.False( gate.HoldsFrames );
        gate.Submitted( new( 1 ), false );
        Assert.True( gate.HoldsFrames );
        gate.FrameCallback( new( 1 ) );
        Assert.True( gate.HoldsFrames );
        gate.Complete( new( 1 ) );
        Assert.False( gate.HoldsFrames );
        gate.Begin( new( 2 ), _ => { } );

        Assert.False( gate.HoldsFrames );
        gate.Abandon( );
        Assert.False( gate.HoldsFrames );
    }
}
