using System.Diagnostics;

namespace SharpMarker.TestSupport;

/// <summary>A warmed batch measurement; callers construct inputs and delegates before entering the measured region.</summary>
public static class HotPathMeasurement
{
    public const string CollectionName = "CPU measurements";

    private const int WarmupMilliseconds = 250;

    private const int BatchSize = 200;

    private const int SampleCount = 7;

    /// <summary>Warm once, then count one operation. Construct input and delegates before calling.</summary>
    public static long AllocatedBytes( Action operation )
    {
        operation( );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        operation( );

        return GC.GetAllocatedBytesForCurrentThread( ) - before;
    }

    public static string Measure( string name, Action operation )
    {
        for ( var warm = 0; warm < BatchSize; warm++ )
        {
            operation( );
        }

        // Give tiered compilation time to settle even when a tiny operation finishes its initial batch in microseconds.
        var warmStarted = Stopwatch.GetTimestamp( );
        while ( Stopwatch.GetElapsedTime( warmStarted ).TotalMilliseconds < WarmupMilliseconds )
        {
            operation( );
        }

        var times = new double[SampleCount];
        var bytes = new long[SampleCount];
        for ( var sample = 0; sample < SampleCount; sample++ )
        {
            var before = GC.GetAllocatedBytesForCurrentThread( );
            var started = Stopwatch.GetTimestamp( );
            for ( var index = 0; index < BatchSize; index++ )
            {
                operation( );
            }

            times[sample] = Stopwatch.GetElapsedTime( started ).TotalMicroseconds / BatchSize;
            bytes[sample] = (GC.GetAllocatedBytesForCurrentThread( ) - before) / BatchSize;
        }

        Array.Sort( times );
        Array.Sort( bytes );

        var timing = $"{name}: median {times[SampleCount / 2]:F3} us/op; batch means {times[0]:F3}-{times[^1]:F3} us/op";

        return $"{timing}; {bytes[SampleCount / 2]} B/op";
    }
}
