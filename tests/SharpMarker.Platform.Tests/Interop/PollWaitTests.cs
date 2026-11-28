using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// The owner loop polls in whole milliseconds rounded up, so it never wakes before a deadline, and to the nanosecond only for a held
/// render whose moment comes sooner.
/// </summary>
public sealed class PollWaitTests
{
    [Theory]
    [InlineData( null, -1 )]
    [InlineData( -1L, 0 )]
    [InlineData( 0L, 0 )]
    [InlineData( 1L, 1 )]
    [InlineData( 50_001L, 6 )]
    [InlineData( long.MaxValue, int.MaxValue )]
    public void ADeadlineIsWaitedForInWholeMillisecondsRoundedUp( long? ticks, int expected )
    {
        var delay = ticks is { } value ? TimeSpan.FromTicks( value ) : ( TimeSpan? ) null;

        var wait = PollWait.Until( delay );

        Assert.Equal( new PollWait( expected ), wait );
    }

    [Fact]
    public void AHeldRenderDueSoonerIsWaitedForExactly( )
    {
        Assert.Equal( new PollWait( 3, 2_400_000 ), new PollWait( 3 ).Sooner( 2_400_000 ) );
        Assert.Equal( new PollWait( 1, 500_000 ), new PollWait( -1 ).Sooner( 500_000 ) );
        Assert.Equal( new PollWait( 2, 2_000_000 ), new PollWait( 5 ).Sooner( 2_000_000 ) );
    }

    [Fact]
    public void AHeldRenderDueNoSoonerLeavesTheWaitAsItIs( )
    {
        Assert.Equal( new PollWait( 2 ), new PollWait( 2 ).Sooner( 2_400_000 ) );
        Assert.Equal( new PollWait( 2 ), new PollWait( 2 ).Sooner( 2_000_000 ) );
        Assert.Equal( PollWait.Immediately, PollWait.Immediately.Sooner( 500_000 ) );
    }

    [Fact]
    public void ANegativeExactWaitIsRefused( )
    {
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => new PollWait( 2 ).Sooner( -1 ) );
    }
}
