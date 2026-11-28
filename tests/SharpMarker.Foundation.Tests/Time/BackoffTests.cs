using SharpMarker.Foundation;

namespace SharpMarker.Foundation.Tests;

public sealed class BackoffTests
{
    private static readonly Backoff OneToThirtySeconds = new( TimeSpan.FromSeconds( 1 ), TimeSpan.FromSeconds( 30 ) );

    [Theory]
    [InlineData( 0, 1 )]
    [InlineData( 0.25, 1 )]
    [InlineData( 1, 2 )]
    [InlineData( 2, 4 )]
    [InlineData( 8, 16 )]
    [InlineData( 14.5, 29 )]
    [InlineData( 15, 30 )]
    [InlineData( 16, 30 )]
    [InlineData( 30, 30 )]
    [InlineData( 3600, 30 )]
    public void EachWaitDoublesTheLastBetweenTheFirstAndTheLongest( double previousSeconds, double nextSeconds )
    {
        var next = OneToThirtySeconds.After( TimeSpan.FromSeconds( previousSeconds ) );

        Assert.Equal( TimeSpan.FromSeconds( nextSeconds ), next );
    }

    [Fact]
    public void TheLongestWaitAfterTheLongestWaitIsTheLongest( )
    {
        Assert.Equal( TimeSpan.MaxValue, new Backoff( TimeSpan.FromSeconds( 1 ), TimeSpan.MaxValue ).After( TimeSpan.MaxValue ) );
    }

    // Whole ticks: 2 ticks doubles to 4 under a cap of 5, where halving the cap in floating point rounded it to 2 and answered 5.
    [Theory]
    [InlineData( 1, 2 )]
    [InlineData( 2, 4 )]
    [InlineData( 3, 5 )]
    [InlineData( 5, 5 )]
    public void WaitsAreExactInWholeTicks( long previousTicks, long nextTicks )
    {
        var backoff = new Backoff( TimeSpan.FromTicks( 1 ), TimeSpan.FromTicks( 5 ) );

        Assert.Equal( TimeSpan.FromTicks( nextTicks ), backoff.After( TimeSpan.FromTicks( previousTicks ) ) );
    }

    [Fact]
    public void ANegativeWaitBeforeCountsAsNone( )
    {
        Assert.Equal( OneToThirtySeconds.First, OneToThirtySeconds.After( TimeSpan.MinValue ) );
        Assert.Equal( OneToThirtySeconds.First, OneToThirtySeconds.After( TimeSpan.FromSeconds( -3 ) ) );
    }

    [Fact]
    public void AnEmptyBackoffRefusesToAnswer( )
    {
        Assert.Throws<InvalidOperationException>( ( ) => default( Backoff ).After( TimeSpan.FromSeconds( 1 ) ) );
    }

    [Fact]
    public void AFirstWaitMustBeLongerThanNothing( )
    {
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => new Backoff( TimeSpan.Zero, TimeSpan.FromSeconds( 30 ) ) );
    }

    [Fact]
    public void TheLongestWaitMayNotBeShorterThanTheFirst( )
    {
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => new Backoff( TimeSpan.FromSeconds( 2 ), TimeSpan.FromSeconds( 1 ) ) );
    }
}
