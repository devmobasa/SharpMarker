namespace SharpMarker.Rendering;

/// <summary>
/// How much work the vector paths have done in this process. Vector and scalar paths give identical pixels, so only a count can show that a
/// build takes the vector code: the Native AOT frame harness reads it to prove that the release baseline runs the spotlight's vector
/// columns rather than falling back.
/// </summary>
public static class VectorWork
{
    private static long _spotlightPixels;

    /// <summary>Pixels the spotlight sampler has sampled four at a time since the process started.</summary>
    public static long SpotlightPixels => Interlocked.Read( ref _spotlightPixels );

    internal static void AddSpotlightPixels( long count ) => Interlocked.Add( ref _spotlightPixels, count );
}
