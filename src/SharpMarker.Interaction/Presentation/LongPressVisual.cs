using SharpMarker.Domain;

namespace SharpMarker.Interaction.Presentation;

/// <summary>Screen-space feedback for a stationary canvas finger; never part of the document or exports.</summary>
public sealed record LongPressVisual( Point2 Center, float Progress );

public static class LongPressRing
{
    public const float FingertipClearanceRadiusLogicalPx = 36;

    public const float BackingStrokeWidthLogicalPx = 9;
}
