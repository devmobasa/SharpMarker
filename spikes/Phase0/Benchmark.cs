using System.Diagnostics;

namespace SharpMarker.Spikes;

internal static class Benchmark
{
    public static double P95( Action action, int count = 300 )
    {
        for ( var i = 0; i < 30; i++ )
        {
            action( );
        }

        var times = new double[count];
        for ( var i = 0; i < count; i++ )
        {
            var start = Stopwatch.GetTimestamp( );
            action( );
            times[i] = Stopwatch.GetElapsedTime( start ).TotalMilliseconds;
        }

        Array.Sort( times );

        return times[( int ) Math.Ceiling( count * .95 ) - 1];
    }

    public static void Require( bool passed, string contract )
    {
        if ( !passed )
        {
            throw new InvalidOperationException( "Spike contract failed: " + contract );
        }
    }
}
