using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

public class FrameRequestCoalescerTests
{
    [Fact]
    public void ExceptionAfterCallbackCreationAbandonsTheSubmissionAndAllowsAnotherFrame( )
    {
        var frames = new FrameRequestCoalescer( true );
        var destroyed = false;
        long old = 0;
        Assert.Throws<IOException>( ( ) => frames.Submit( token =>
        {
            old = token;

            throw new IOException( "Attach failed after requesting Frame." );
        }, ( ) => destroyed = true ) );

        Assert.True( destroyed );
        Assert.False( frames.IsAwaitingFrameCallback );
        Assert.False( frames.CompleteFrameCallback( old )
            .Accepted );

        Assert.True( frames.TryScheduleRender( ) );
    }

    [Fact]
    public void TryScheduleRender_CoalescesRequestsUntilFrameCallbackCompletes( )
    {
        var coalescer = new FrameRequestCoalescer( useFrameCallbacks: true );
        Assert.True( coalescer.TryScheduleRender( ) );
        var callbackToken = coalescer.MarkFrameSubmitted( );
        for ( var i = 0; i < 1_000; i++ )
        {
            Assert.False( coalescer.TryScheduleRender( ) );
        }

        var completion = coalescer.CompleteFrameCallback( callbackToken );
        Assert.True( completion.Accepted );
        Assert.True( completion.HadPendingRender );
        Assert.True( coalescer.TryScheduleRender( ) );
    }

    [Fact]
    public void TryScheduleRender_WithoutFrameCallbacksNeverDefersRendering( )
    {
        var coalescer = new FrameRequestCoalescer( useFrameCallbacks: false );
        Assert.True( coalescer.TryScheduleRender( ) );
        var callbackToken = coalescer.MarkFrameSubmitted( );
        Assert.True( coalescer.TryScheduleRender( ) );
        Assert.False( coalescer.CompleteFrameCallback( callbackToken )
            .Accepted );
    }

    [Fact]
    public void DeferRender_KeepsRequestPendingUntilABufferCanBeSubmitted( )
    {
        var coalescer = new FrameRequestCoalescer( useFrameCallbacks: true );
        coalescer.DeferRender( );
        Assert.True( coalescer.HasPendingRender );
        Assert.True( coalescer.TryScheduleRender( ) );
        _ = coalescer.MarkFrameSubmitted( );
        Assert.False( coalescer.HasPendingRender );
    }

    [Fact]
    public void MarkFrameSubmitted_WithoutFrameCallbacksClearsDeferredRender( )
    {
        var coalescer = new FrameRequestCoalescer( useFrameCallbacks: false );
        coalescer.DeferRender( );
        _ = coalescer.MarkFrameSubmitted( );
        Assert.False( coalescer.HasPendingRender );
    }

    [Fact]
    public void CompleteFrameCallback_IgnoresStaleTokenWithoutUnlockingCurrentFrame( )
    {
        var coalescer = new FrameRequestCoalescer( useFrameCallbacks: true );
        var currentToken = coalescer.MarkFrameSubmitted( );
        coalescer.DeferRender( );
        var stale = coalescer.CompleteFrameCallback( currentToken + 1 );
        Assert.False( stale.Accepted );
        Assert.False( coalescer.TryScheduleRender( ) );
        Assert.True( coalescer.CompleteFrameCallback( currentToken )
            .Accepted );
    }
}
