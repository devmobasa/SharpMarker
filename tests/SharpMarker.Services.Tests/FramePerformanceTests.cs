using System.Text.Json;
using SharpMarker.Services.Diagnostics;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class FramePerformanceTests
{
    [Fact]
    public void AnOverloadedSecondUsesItsMaximumAndTheNextSecondStartsWithFreshSamples( )
    {
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, systemTime: new( Timestamp: false ) );
        var ring = new FramePerformanceRing( time );
        for ( var frame = 0; frame < 4096; frame++ )
        {
            ring.Record( 1, 60 );
        }

        ring.Record( 20, 60 );
        Assert.Equal( new FrameBucket( 0, 4097, 20, 20 ), Assert.Single( ring.Snapshot( ).Buckets ) );
        time.Timestamp = 1;
        ring.Record( 2, 60 );
        Assert.Equal( new FrameBucket( 1, 1, 2, 2 ), ring.Snapshot( ).Buckets[^1] );
    }

    [Fact]
    public void PercentileCountsQuietSecondsAndTheRingWrapsWithoutKeepingOldFrames( )
    {
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, systemTime: new( Timestamp: false ) );
        var ring = new FramePerformanceRing( time );
        for ( var frame = 1; frame <= 100; frame++ )
        {
            ring.Record( frame, 100 );
        }

        Assert.Equal( new FrameBucket( 0, 100, 95, 100 ), Assert.Single( ring.Snapshot( ).Buckets ) );
        time.Timestamp = 2;
        var quiet = ring.Snapshot( );
        Assert.Equal( new FrameBucket( 1, 0, 0, 0 ), quiet.Buckets[1] );
        Assert.Equal( new FrameBucket( 2, 0, 0, 0 ), quiet.Buckets[2] );
        Assert.Equal( 10, quiet.BudgetMs );

        time.Timestamp = 122;
        ring.Record( 7, 50 );
        var wrapped = ring.Snapshot( );
        Assert.Equal( 120, wrapped.Buckets.Length );
        Assert.Equal( 3, wrapped.Buckets[0].Second );
        Assert.Equal( new FrameBucket( 122, 1, 7, 7 ), wrapped.Buckets[^1] );
        Assert.Equal( 20, wrapped.BudgetMs );
    }

    [Fact]
    public void ReadyAndShowMarksSurviveQuietTimeAndTheNextFrameDrawnCompletesOnlyOneMark( )
    {
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, systemTime: new( Timestamp: false ) );
        var ring = new FramePerformanceRing( time );
        ring.Ready( 42 );
        ring.Ready( 99 );
        ring.Showing( );
        time.Timestamp = 10;
        Assert.Null( ring.Snapshot( ).FirstShownMs );

        ring.Record( 2, 60 );
        time.Timestamp = 20;
        ring.Record( 3, 60 );
        var snapshot = ring.Snapshot( );
        Assert.Equal( 42, snapshot.ReadyMs );
        Assert.Equal( 10_000, snapshot.FirstShownMs );
    }

    [Fact]
    public void RecordingAndWrappingAllocateNothingAfterConstruction( )
    {
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, systemTime: new( Timestamp: false ) );
        var ring = new FramePerformanceRing( time );
        ring.Record( 2, 60 );
        _ = ring.Snapshot( );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var second = 1; second <= 1000; second++ )
        {
            time.Timestamp = second;
            ring.Record( 2, 60 );
        }

        Assert.Equal( 0, GC.GetAllocatedBytesForCurrentThread( ) - before );
    }

    [Fact]
    public void OldRepliesMeanUnsupportedAndNewRepliesKeepExactBucketValues( )
    {
        var old = JsonSerializer.Deserialize( """{"state":"available","entries":[]}""", DoctorJson.Default.ReceivedCommandsReport );
        Assert.NotNull( old );
        Assert.Null( old.Performance );

        var performance = new FramePerformance( [new( 17, 9, 2.5, 3.75 )], 10, 12, 24 );
        var report = new ReceivedCommandsReport( ReceivedCommandsState.Available, [] ) { Performance = performance };
        var json = JsonSerializer.Serialize( report, DoctorJson.Default.ReceivedCommandsReport );
        var read = JsonSerializer.Deserialize( json, DoctorJson.Default.ReceivedCommandsReport );
        Assert.NotNull( read );
        Assert.NotNull( read.Performance );
        Assert.Equal( performance.Buckets[0], Assert.Single( read.Performance.Buckets ) );
        Assert.Equal( 24, read.Performance.FirstShownMs );
    }
}
