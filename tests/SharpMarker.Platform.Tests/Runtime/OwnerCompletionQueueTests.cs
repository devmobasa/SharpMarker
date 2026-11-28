using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

public sealed class OwnerCompletionQueueTests
{
    [Fact]
    public void WakeDeliversEveryResultAndDisposesFailedAndLatePayloads( )
    {
        var disposed = new List<int>( );
        using var queue = new OwnerCompletionQueue<int>( disposed.Add );
        queue.Post( 1 );
        queue.Post( 2 );
        Assert.True( PosixInterop.Poll( -1, queue.FileDescriptor, false, 10 )
            .WakeReadable );

        queue.Acknowledge( );
        var handled = new List<int>( );
        Assert.Throws<AggregateException>( ( ) => queue.Drain( value =>
        {
            handled.Add( value );
            if ( value == 1 )
            {
                throw new InvalidOperationException( );
            }
        } ) );

        Assert.Equal( [1, 2], handled );
        Assert.Equal( [1], disposed );
        queue.Post( 3 );
        queue.Dispose( );
        Assert.False( queue.Post( 4 ) );
        Assert.Equal( [1, 3, 4], disposed );
    }

    [Fact]
    public void AThrowingDisposerDoesNotSkipOtherPayloadsOrDisposeTwiceOnClose( )
    {
        var attempted = new List<int>( );
        var queue = new OwnerCompletionQueue<int>( value =>
        {
            attempted.Add( value );
            if ( value == 1 )
            {
                throw new InvalidOperationException( "Dispose proof" );
            }
        } );

        queue.Post( 1 );
        queue.Post( 2 );
        Assert.Throws<AggregateException>( queue.Dispose );
        Assert.Equal( [1, 2], attempted );
        queue.Dispose( );
    }
}
