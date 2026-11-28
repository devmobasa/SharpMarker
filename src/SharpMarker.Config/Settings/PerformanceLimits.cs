namespace SharpMarker.Config;

/// <summary>How many frame buffers the overlay may cycle through, which configuration keeps to and Settings offers.</summary>
public static class PerformanceLimits
{
    public const int DefaultBufferCount = 3;

    public const int MinimumBufferCount = 1;

    public const int MaximumBufferCount = 4;
}
