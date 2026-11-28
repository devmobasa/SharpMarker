namespace SharpMarker.Config;

/// <summary>Authored click-ring appearance and the seed for its remembered overlay switch.</summary>
public sealed record ClickHighlightConfig
{
    public bool Enabled { get; init; }

    /// <summary>The ring expands from one quarter of this radius to the full radius.</summary>
    public float Radius { get; init; } = ClickHighlightLimits.DefaultRadius;

    public float OutlineThickness { get; init; } = ClickHighlightLimits.DefaultOutlineThickness;

    public int DurationMs { get; init; } = ClickHighlightLimits.DefaultDurationMs;

    public string FillColor { get; init; } = ClickHighlightLimits.DefaultFillColor;

    public string OutlineColor { get; init; } = ClickHighlightLimits.DefaultOutlineColor;

    /// <summary>Take RGB from the current pen and keep each configured colour's alpha.</summary>
    public bool UsePenColor { get; init; }

    public ClickHighlightConfig Normalize( ) => this with
    {
        Radius = ConfigValues.Clamp( Radius, ClickHighlightLimits.MinimumRadius, ClickHighlightLimits.MaximumRadius, ClickHighlightLimits.DefaultRadius ),
        OutlineThickness = ConfigValues.Clamp( OutlineThickness, ClickHighlightLimits.MinimumOutlineThickness,
            ClickHighlightLimits.MaximumOutlineThickness, ClickHighlightLimits.DefaultOutlineThickness ),
        DurationMs = Math.Clamp( DurationMs, ClickHighlightLimits.MinimumDurationMs, ClickHighlightLimits.MaximumDurationMs ),
        FillColor = Color( FillColor, ClickHighlightLimits.DefaultFillColor ),
        OutlineColor = Color( OutlineColor, ClickHighlightLimits.DefaultOutlineColor )
    };

    private static string Color( string? value, string fallback ) => HexColors.Normalize( value ) ?? fallback;
}

/// <summary>Wayscriber 0.9's ranges, with defaults that draw this version's expanding amber rings.</summary>
public static class ClickHighlightLimits
{
    public const int MinimumRadius = 16;

    public const int MaximumRadius = 160;

    public const int DefaultRadius = 48;

    public const int MinimumOutlineThickness = 1;

    public const int MaximumOutlineThickness = 12;

    public const int DefaultOutlineThickness = 4;

    public const int MinimumDurationMs = 150;

    public const int MaximumDurationMs = 1500;

    public const int DefaultDurationMs = 500;

    public const string DefaultFillColor = "#00000000";

    public const string DefaultOutlineColor = "#ffc107ff";
}
