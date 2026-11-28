namespace SharpMarker.Config;

/// <summary>Wayscriber's <c>[laser]</c>: the ink the Laser leaves, which holds and then fades as one group.</summary>
public sealed partial record PresentationConfig
{
    /// <summary>The ink's colour, as <see cref="HexColors"/> reads it, independent of the pen and its quick colours.</summary>
    public string LaserColor { get; init; } = LaserValues.DefaultColor;

    /// <summary>The width of the bright core; the glow around it is about three times as wide.</summary>
    public float LaserWidth { get; init; } = LaserValues.DefaultWidth;

    /// <summary>How long the ink stays fully visible after the latest release.</summary>
    public int LaserHoldMs { get; init; } = LaserValues.DefaultHoldMs;

    /// <summary>How long it then takes to fade out; 0 removes it at the end of the hold.</summary>
    public int LaserFadeMs { get; init; } = LaserValues.DefaultFadeMs;

    private PresentationConfig WithNormalizedLaser( ) => this with
    {
        LaserColor = HexColors.Normalize( LaserColor ) ?? LaserValues.DefaultColor,
        LaserWidth = ConfigValues.Clamp( LaserWidth, LaserValues.MinimumWidth, LaserValues.MaximumWidth, LaserValues.DefaultWidth ),
        LaserHoldMs = Math.Clamp( LaserHoldMs, 0, LaserValues.MaximumHoldMs ),
        LaserFadeMs = Math.Clamp( LaserFadeMs, 0, LaserValues.MaximumFadeMs )
    };
}

/// <summary>Wayscriber's laser ranges and defaults.</summary>
public static class LaserValues
{
    /// <summary>Wayscriber's [1.0, 0.16, 0.12, 1.0].</summary>
    public const string DefaultColor = "#ff291f";

    public const float DefaultWidth = 6;

    public const float MinimumWidth = 2;

    public const float MaximumWidth = 30;

    public const int DefaultHoldMs = 1200;

    public const int MaximumHoldMs = 30000;

    public const int DefaultFadeMs = 500;

    public const int MaximumFadeMs = 5000;
}
