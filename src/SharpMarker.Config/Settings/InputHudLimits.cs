namespace SharpMarker.Config;

/// <summary>The HUD's configurable timings, label sizes and chip count, shared by configuration and Settings.</summary>
public static class InputHudLimits
{
    public const int DefaultFadeMs = 350;

    public const int MaximumFadeMs = 5000;

    public const float DefaultFontSize = 13;

    public const int MinimumFontSize = 6;

    public const int MaximumFontSize = 72;

    public const int DefaultDisplayMs = 1600;

    public const int MinimumDisplayMs = 300;

    public const int MaximumDisplayMs = 10_000;

    public const int DefaultMaxEntries = 6;

    public const int MinimumMaxEntries = 1;

    public const int MaximumMaxEntries = 12;
}
