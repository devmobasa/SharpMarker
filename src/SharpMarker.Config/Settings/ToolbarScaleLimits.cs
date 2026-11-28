namespace SharpMarker.Config;

/// <summary>The toolbar's authored size, applied in addition to the output's device scale.</summary>
public static class ToolbarScaleLimits
{
    public const float Minimum = 0.5f;

    public const float Maximum = 3;

    public const float Default = 1;

    public static float Nearest( float scale ) => SizeSteps.Nearest( scale, Minimum, Maximum );
}
