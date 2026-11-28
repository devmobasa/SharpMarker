using SharpMarker.Domain;

namespace SharpMarker.Interaction.Input;

/// <summary>Semantic touchpad input. Scale is relative to begin; translation and rotation never enter Interaction.</summary>
public abstract record TouchpadPinchEvent( long Timestamp ) : InputEvent( Timestamp );

public sealed record TouchpadPinchStarted( long Timestamp, Point2 Position, uint Fingers ) : TouchpadPinchEvent( Timestamp );

public sealed record TouchpadPinchUpdated( long Timestamp, float Scale ) : TouchpadPinchEvent( Timestamp );

public sealed record TouchpadPinchEnded( long Timestamp, bool Canceled ) : TouchpadPinchEvent( Timestamp );

public static class TouchpadPinchLimits
{
    public const uint MinimumFingers = 2;
}
