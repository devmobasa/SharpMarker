using SharpMarker.Foundation;

namespace SharpMarker.Foundation.Tests;

public sealed class FailureCauseTests
{
    [Fact]
    public void OutOfMemoryIsFoundOnItsOwn( ) => Assert.True( FailureCause.IsOutOfMemory( new OutOfMemoryException( ) ) );

    [Fact]
    public void OutOfMemoryNestedInsideAggregatesRemainsFatal( )
    {
        Assert.True( FailureCause.IsOutOfMemory( new AggregateException( new IOException( ), new AggregateException( new OutOfMemoryException( ) ) ) ) );
        Assert.False( FailureCause.IsOutOfMemory( new AggregateException( new IOException( ) ) ) );
    }

    [Fact]
    public void OutOfMemoryWrappedByAnotherErrorIsNotFollowed( ) =>
        Assert.False( FailureCause.IsOutOfMemory( new InvalidOperationException( "wrapped", new OutOfMemoryException( ) ) ) );
}
