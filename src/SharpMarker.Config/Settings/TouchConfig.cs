using System.Text.Json.Serialization;

namespace SharpMarker.Config;

public enum FingerDrawing
{
    [JsonStringEnumMemberName( TouchNames.Always )] Always,

    [JsonStringEnumMemberName( TouchNames.UnlessPenNearby )] UnlessPenNearby,

    [JsonStringEnumMemberName( TouchNames.Never )] Never
}

public sealed record TouchConfig
{
    /// <summary>Null follows the rollout default; a chosen false remains off when that default changes.</summary>
    public bool? Gestures { get; init; }

    public bool TouchpadPinch { get; init; } = true;

    public bool TwoFingerTapUndo { get; init; } = true;

    public bool ThreeFingerTapRedo { get; init; }

    public FingerDrawing FingerDrawing { get; init; } = FingerDrawing.UnlessPenNearby;

    public TouchConfig Normalize( ) => this with
    {
        FingerDrawing = Enum.IsDefined( FingerDrawing ) ? FingerDrawing : FingerDrawing.UnlessPenNearby
    };
}
