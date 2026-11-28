namespace SharpMarker.Rendering.Tests;

internal static class AllocationMeasurement
{
    private const int MeasurementSamples = 5;

    /// <summary>
    /// Measure an already warmed, repeatable batch. The bounded minimum excludes intermittent runner/interop overhead;
    /// a recurring allocation remains in every sample. Construct the delegate and warm its resources before measuring.
    /// </summary>
    internal static long Minimum( Action batch )
    {
        var minimum = long.MaxValue;
        for ( var sample = 0; sample < MeasurementSamples; sample++ )
        {
            var before = GC.GetAllocatedBytesForCurrentThread( );
            batch( );
            minimum = Math.Min( minimum, GC.GetAllocatedBytesForCurrentThread( ) - before );
        }

        return minimum;
    }
}
