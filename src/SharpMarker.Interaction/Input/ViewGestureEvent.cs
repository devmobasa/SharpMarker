using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Input;

/// <summary>A semantic view change, routed only to the canvas that owned the first press. Points are logical surface pixels.</summary>
public abstract record ViewGestureEvent( long Timestamp, long Gesture, SurfaceId Owner ) : InputEvent( Timestamp );

/// <summary>The first transform includes all travel since joining, before the start threshold was crossed.</summary>
public sealed record ViewGestureStarted( long Timestamp, long Gesture, SurfaceId Owner, Point2 PreviousCentroid, Point2 Centroid,
    float Scale ) : ViewGestureEvent( Timestamp, Gesture, Owner );

public sealed record ViewGestureUpdated( long Timestamp, long Gesture, SurfaceId Owner, Point2 PreviousCentroid, Point2 Centroid,
    float Scale ) : ViewGestureEvent( Timestamp, Gesture, Owner );

public sealed record ViewGestureEnded( long Timestamp, long Gesture, SurfaceId Owner, ViewGestureEndReason Reason )
    : ViewGestureEvent( Timestamp, Gesture, Owner );

internal static class TouchThresholds
{
    internal const float TouchSlopLogicalPx = 8;

    internal const int JoinWindowMs = 120;

    internal const int TapDurationMs = 250;

    internal const int TapReleaseSpreadMs = 80;

    internal const float GestureStartSpanPx = 24;

    internal const float GestureStartCentroidPx = 16;

    internal const float MinimumSpanLogicalPx = 24;

    internal const float FrameScaleMinimum = 0.8f;

    internal const float FrameScaleMaximum = 1.25f;

    internal const float SnapEnterZoom = 1.02f;

    internal const float SnapExitZoom = 1.04f;

    internal const float SnapRoundingTolerance = 0.000001f;

    internal const int MaximumContacts = 5;
}
