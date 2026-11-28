namespace SharpMarker.Config;

/// <summary>The background service's timing settings, which configuration keeps to and Settings offers.</summary>
public static class DaemonLimits
{
    public const int DefaultActivationDebounceMs = 250;

    public const int MaximumActivationDebounceMs = 10_000;

    public const int DefaultUpdateCheckHours = 24;

    public const int MinimumUpdateCheckHours = 1;

    public const int MaximumUpdateCheckHours = 720;
}
