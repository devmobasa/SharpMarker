using System.Text.Json.Serialization;

namespace SharpMarker.Config;

public sealed record TabletConfig
{
    /// <summary>Null follows the rollout default; a chosen false remains off when that default changes.</summary>
    public bool? Enabled { get; init; }

    [JsonIgnore]
    public bool IsEnabled => Enabled == true;

    public bool Pressure { get; init; } = true;

    public int MinimumWidth { get; init; } = TabletLimits.DefaultMinimumWidthPercent;

    public bool AutoEraser { get; init; } = true;

    public TabletConfig Normalize( ) => this with
    {
        MinimumWidth = Math.Clamp( MinimumWidth, TabletLimits.MinimumWidthPercent, TabletLimits.FullWidthPercent )
    };
}

public static class TabletLimits
{
    public const int DefaultMinimumWidthPercent = 25;

    public const int MinimumWidthPercent = 5;

    public const int FullWidthPercent = 100;
}
