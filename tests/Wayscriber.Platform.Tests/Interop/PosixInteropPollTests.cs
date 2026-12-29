using System.Diagnostics;
using Wayscriber.Platform.Wayland;
using Wayscriber.TestSupport;

namespace Wayscriber.Platform.Tests;

public sealed class PosixInteropPollTests
{
    [Fact]
    public void NormalDispatch_WaitsOnlyForReadableWaylandData( )
    {
        Assert.Equal( 0x001, PosixInterop.GetWaylandPollEvents( waitForWritable: false ) );
    }

    [Fact]
    public void BlockedFlush_AlsoWaitsForWritableWaylandSocket( )
    {
        Assert.Equal( 0x005, PosixInterop.GetWaylandPollEvents( waitForWritable: true ) );
    }

    [Fact]
    public void PollFd_MatchesLinuxNativeLayout( )
    {
        Assert.Equal( 8, PosixInterop.GetPollFdSize( ) );
    }

    [Fact]
    public void Poll_RejectsTimeoutsBelowInfinite( )
    {
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => PosixInterop.Poll( -1, -1, waitForWaylandWritable: false, timeoutMilliseconds: -2 ) );
    }

    [Fact]
    public void Poll_ZeroTimeoutReturnsImmediatelyWhenNothingIsReady( )
    {
        var waylandFd = PosixInterop.CreateEventFd( );
        var wakeFd = PosixInterop.CreateEventFd( );
        try
        {
            var result = PosixInterop.Poll( waylandFd, wakeFd, waitForWaylandWritable: false, timeoutMilliseconds: 0 );

            Assert.False( result.WaylandReadable );
            Assert.False( result.WaylandWritable );
            Assert.False( result.WaylandFailed );
            Assert.False( result.WakeReadable );
            Assert.False( result.WakeFailed );
        }
        finally
        {
            PosixInterop.Close( waylandFd );
            PosixInterop.Close( wakeFd );
        }
    }

    [Fact]
    public void ExactPoll_WaitsAtLeastItsNanoseconds( )
    {
        var waylandFd = PosixInterop.CreateEventFd( );
        var wakeFd = PosixInterop.CreateEventFd( );
        try
        {
            var started = Stopwatch.GetTimestamp( );
            var result = PosixInterop.Poll( waylandFd, wakeFd, waitForWaylandWritable: false, new PollWait( 3, 2_500_000 ) );
            var elapsed = Stopwatch.GetElapsedTime( started );

            Assert.False( result.WaylandReadable );
            Assert.False( result.WakeReadable );
            Assert.True( elapsed >= TimeSpan.FromTicks( 25_000 ), $"returned after {elapsed.TotalMilliseconds} ms" );
        }
        finally
        {
            PosixInterop.Close( waylandFd );
            PosixInterop.Close( wakeFd );
        }
    }

    [Fact]
    public void ExactPoll_ReturnsAtOnceForAReadyDescriptor( )
    {
        var waylandFd = PosixInterop.CreateEventFd( );
        var wakeFd = PosixInterop.CreateEventFd( );
        try
        {
            PosixInterop.SignalEventFd( wakeFd );

            var result = PosixInterop.Poll( waylandFd, wakeFd, waitForWaylandWritable: false, new PollWait( 60_000, 60_000_000_000 ) );

            Assert.True( result.WakeReadable );
            Assert.False( result.WaylandReadable );
        }
        finally
        {
            PosixInterop.Close( waylandFd );
            PosixInterop.Close( wakeFd );
        }
    }

    [Theory]
    [InlineData( -1, 0, 100, 1_000, -1 )]
    [InlineData( 100, 200, 200, 1_000, 100 )]
    [InlineData( 100, 200, 250, 1_000, 50 )]
    [InlineData( 100, 200, 251, 1_000, 49 )]
    [InlineData( 100, 200, 300, 1_000, 0 )]
    [InlineData( 100, 200, 350, 1_000, 0 )]
    public void RemainingPollTimeout_PreservesTheOriginalDeadline( int originalTimeoutMilliseconds, long startedTimestamp, long currentTimestamp,
        long timestampFrequency, int expected )
    {
        Assert.Equal( expected,
            PosixInterop.GetRemainingPollTimeoutMilliseconds( originalTimeoutMilliseconds, startedTimestamp, currentTimestamp, timestampFrequency ) );
    }

    [Fact]
    public void DrainEventFd_ReturnsImmediatelyWhenUnsignaled( )
    {
        var fd = PosixInterop.CreateEventFd( );
        try
        {
            PosixInterop.DrainEventFd( fd );
        }
        finally
        {
            PosixInterop.Close( fd );
        }
    }
}
