using SharpMarker.Foundation;

namespace SharpMarker.Foundation.Tests;

/// <summary>
/// Shutdown waits for work that may have joined several tasks, as the operation workers and the frozen PNG encodes do. Only the first of
/// their failures once reached the shutdown log.
/// </summary>
public sealed class ShutdownWaitTests
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds( 5 );

    [Fact]
    public void EveryFailureOfJoinedWorkIsThrown( )
    {
        var joined = Task.WhenAll( Task.FromException( new IOException( "first" ) ), Task.FromException( new InvalidOperationException( "second" ) ) );

        var thrown = Assert.Throws<AggregateException>( ( ) => ShutdownWait.For( joined, Budget ) );

        Assert.Collection( thrown.InnerExceptions, first => Assert.IsType<IOException>( first ), second => Assert.IsType<InvalidOperationException>( second ) );
    }

    [Fact]
    public void ASingleFailureIsThrownAsItself( )
    {
        var failed = Task.FromException( new IOException( "only" ) );

        var thrown = Assert.Throws<IOException>( ( ) => ShutdownWait.For( failed, Budget ) );

        Assert.Equal( "only", thrown.Message );
    }

    [Fact]
    public void CancelledWorkIsThrownAsACancellation( )
    {
        var cancelled = Task.FromCanceled( new CancellationToken( canceled: true ) );

        Assert.ThrowsAny<OperationCanceledException>( ( ) => ShutdownWait.For( cancelled, Budget ) );
    }
}
