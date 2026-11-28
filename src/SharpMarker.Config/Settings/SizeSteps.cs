namespace SharpMarker.Config;

/// <summary>How a size chosen for part of the interface steps: by a tenth, in the keys, the wheel and the sliders alike.</summary>
public static class SizeSteps
{
    public const float Step = 1 / StepsPerUnit;

    private const float StepsPerUnit = 10;

    private const float PercentOfDefaultSize = 100;

    /// <summary>A size as the percentage a notice names.</summary>
    public static int Percent( float scale ) => ( int ) MathF.Round( scale * PercentOfDefaultSize );

    /// <summary>The nearest size a step can reach, as adding steps alone would keep and show values such as 1.3000001.</summary>
    public static float Nearest( float scale, float minimum, float maximum ) =>
        Math.Clamp( MathF.Round( scale * StepsPerUnit ) / StepsPerUnit, minimum, maximum );
}
