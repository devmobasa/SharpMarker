using Wayscriber.Domain;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Interaction.Input;

/// <summary>A completed tap, emitted on the last lift and routed only to its owning canvas. Position is in logical surface pixels.</summary>
public sealed record TouchTap( long Timestamp, int Fingers, long Gesture, SurfaceId Owner, Point2 Position ) : InputEvent( Timestamp );
