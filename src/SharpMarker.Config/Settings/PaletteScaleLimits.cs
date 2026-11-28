namespace SharpMarker.Config;

/// <summary>The command palette's size, applied in addition to the output's device scale.</summary>
public static class PaletteScaleLimits
{
    public const float Minimum = 0.8f;

    public const float Maximum = 2.5f;

    public const float Default = 1;

    public static float Nearest( float scale ) => SizeSteps.Nearest( scale, Minimum, Maximum );
}
