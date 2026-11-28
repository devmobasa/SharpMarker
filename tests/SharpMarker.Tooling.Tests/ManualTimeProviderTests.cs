using SharpMarker.TestSupport;

namespace SharpMarker.Tooling.Tests;

public sealed class ManualTimeProviderTests
{
    private const long NonStopwatchFrequency = 7;

    private const long InitialTimestamp = 1;

    private const int FirstDeadlineMilliseconds = 1001;

    private const int RearmedDelayMilliseconds = 5;

    [Fact]
    public void ManualAdvanceMovesMonotonicAndUtcTimeByTheConfiguredFrequency( )
    {
        var origin = DateTimeOffset.UnixEpoch;
        var time = new ManualTimeProvider( timestamp: InitialTimestamp, frequency: NonStopwatchFrequency, utcNow: origin );

        Assert.Equal( 1, time.GetTimestamp( ) );
        Assert.Equal( origin, time.GetUtcNow( ) );
        time.Advance( TimeSpan.FromSeconds( 2 ) );

        Assert.Equal( 7, time.TimestampFrequency );
        Assert.Equal( 15, time.GetTimestamp( ) );
        Assert.Equal( TimeSpan.FromSeconds( 2 ), time.GetElapsedTime( 1, 15 ) );
        Assert.Equal( origin.AddSeconds( 2 ), time.GetUtcNow( ) );
    }

    [Fact]
    public void OneShotTimersFireAtTheirDeadlineAndCanRearmFromTheirCallback( )
    {
        var time = new ManualTimeProvider( timestamp: 0, utcNow: DateTimeOffset.UnixEpoch, timers: ManualTimeProvider.TimerScheduling.Manual );
        var calls = new List<long>( );
        ITimer? timer = null;

        void Fire( object? _ )
        {
            calls.Add( time.GetTimestamp( ) );
            if ( calls.Count == 1 )
            {
                Assert.True( timer!.Change( TimeSpan.FromMilliseconds( RearmedDelayMilliseconds ), Timeout.InfiniteTimeSpan ) );
            }
        }

        using ( timer = time.CreateTimer( Fire, null, TimeSpan.FromMilliseconds( FirstDeadlineMilliseconds ), Timeout.InfiniteTimeSpan ) )
        {
            time.Advance( TimeSpan.FromMilliseconds( 1000 ) );
            Assert.Empty( calls );
            time.Advance( TimeSpan.FromMilliseconds( 1 ) );
            Assert.Equal( [1001L], calls );

            time.Advance( TimeSpan.FromMilliseconds( 4 ) );
            Assert.Equal( [1001L], calls );
            time.Advance( TimeSpan.FromMilliseconds( 1 ) );
            Assert.Equal( [1001L, 1006L], calls );

            time.Advance( TimeSpan.FromMilliseconds( FirstDeadlineMilliseconds ) );
            Assert.Equal( [1001L, 1006L], calls );
            Assert.Equal( 2007, time.GetTimestamp( ) );
            Assert.Equal( 1, time.Timers );
        }
    }

    [Fact]
    public void CancelingAndDisposingATimerPreventItsCallbackAndDisposedTimersRefuseChanges( )
    {
        var time = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        var calls = 0;
        using var timer = time.CreateTimer( _ => calls++, null, TimeSpan.FromMilliseconds( FirstDeadlineMilliseconds ), Timeout.InfiniteTimeSpan );

        Assert.True( timer.Change( Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan ) );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        Assert.Equal( 0, calls );

        Assert.True( timer.Change( TimeSpan.FromMilliseconds( RearmedDelayMilliseconds ), Timeout.InfiniteTimeSpan ) );
        timer.Dispose( );
        Assert.False( timer.Change( TimeSpan.Zero, Timeout.InfiniteTimeSpan ) );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        Assert.Equal( 0, calls );
    }

    [Fact]
    public void ArmedTimersReportTheTimeLeftUntilEachIsDueAndDropOnceFiredOrStopped( )
    {
        var time = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        using var first = time.CreateTimer( _ => { }, null, TimeSpan.FromSeconds( 1 ), Timeout.InfiniteTimeSpan );
        using var second = time.CreateTimer( _ => { }, null, TimeSpan.FromSeconds( 3 ), Timeout.InfiniteTimeSpan );
        using var stopped = time.CreateTimer( _ => { }, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan );

        time.Advance( TimeSpan.FromMilliseconds( 400 ) );
        Assert.Equal( [TimeSpan.FromMilliseconds( 600 ), TimeSpan.FromMilliseconds( 2600 )], time.ArmedTimers( ) );

        time.Advance( TimeSpan.FromMilliseconds( 600 ) );
        Assert.Equal( [TimeSpan.FromSeconds( 2 )], time.ArmedTimers( ) );
    }

    [Fact]
    public void FaultCallbacksReachTheCallerAndCanBeRemovedWithoutMovingTime( )
    {
        var time = new ManualTimeProvider( utcNow: DateTimeOffset.UnixEpoch );
        var timestampFailure = new InvalidOperationException( "timestamp fault" );
        var utcFailure = new IOException( "UTC fault" );
        time.OnStamp = ( ) =>
        {
            throw timestampFailure;
        };

        time.OnUtcNow = ( ) =>
        {
            throw utcFailure;
        };

        Assert.Same( timestampFailure, Assert.Throws<InvalidOperationException>( ( ) => time.GetTimestamp( ) ) );
        Assert.Same( utcFailure, Assert.Throws<IOException>( ( ) => time.GetUtcNow( ) ) );
        time.OnStamp = null;
        time.OnUtcNow = null;

        Assert.Equal( 100000, time.GetTimestamp( ) );
        Assert.Equal( DateTimeOffset.UnixEpoch, time.GetUtcNow( ) );
    }
}
