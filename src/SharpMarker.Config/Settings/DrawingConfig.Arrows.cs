namespace SharpMarker.Config;

/// <summary>The shape of new arrows; each drawn arrow keeps its own style.</summary>
public enum DefaultArrowStyle
{
    Standard, Pointy, Curved
}

/// <summary>Which ends of a new arrow have heads; Both is Wayscriber's double style.</summary>
public enum DefaultArrowHeads
{
    End, Start, Both
}

public sealed partial record DrawingConfig
{
    /// <summary>The minimum head length; the drawn head also scales with stroke width.</summary>
    public float ArrowHeadLength { get; init; } = ArrowConfigLimits.DefaultHeadLengthPx;

    /// <summary>The head's half-angle in degrees.</summary>
    public float ArrowHeadAngle { get; init; } = ArrowConfigLimits.DefaultHeadAngleDegrees;

    public DefaultArrowStyle ArrowStyle { get; init; } = DefaultArrowStyle.Standard;

    public DefaultArrowHeads ArrowHeads { get; init; } = DefaultArrowHeads.End;
}

/// <summary>Configuration and Settings ranges; existing shapes and presets keep the Domain's wider geometry ranges.</summary>
public static class ArrowConfigLimits
{
    public const int DefaultHeadLengthPx = 32;

    public const int MinimumHeadLengthPx = 1;

    public const int MaximumHeadLengthPx = 500;

    public const int DefaultHeadAngleDegrees = 28;

    public const int MinimumHeadAngleDegrees = 15;

    public const int MaximumHeadAngleDegrees = 60;
}
