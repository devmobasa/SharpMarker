namespace SharpMarker.Config;

/// <summary>The shared delay between history playback steps, in milliseconds.</summary>
public static class ReplayPaceLimits
{
    public const int DefaultMs = 600;

    public const int MinimumMs = 100;

    public const int MaximumMs = 5000;

    public const int MillisecondsPerSecond = 1000;
}
