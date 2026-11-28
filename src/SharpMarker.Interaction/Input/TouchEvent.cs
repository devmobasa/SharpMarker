using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Input;

public enum TouchPhase : byte
{
    Down, Motion, Up
}

public enum TouchCancelReason : byte
{
    Compositor, DeviceLost, PenTakeover, SurfaceGone, PageEdge, Overflow, PalmRejected,

    /// <summary>The toolbar moved while the old surface remains connected; physical contacts keep draining.</summary>
    SurfaceRetargeted
}

/// <summary>
/// One admitted physical finger change. Positions and greatest excursion are in toolbar-relative logical pixels; OriginSurface is an
/// opaque, connection-local surface token, valid only for this sequence. Timestamp uses the injected monotonic clock's units.
/// </summary>
public readonly record struct TouchSample( int ContactId, long OriginSurface, Point2 Position, TouchPhase Phase, long Timestamp,
    float GreatestExcursion );

/// <summary>
/// Ordered changes with an owned immutable buffer. Sequence is seat-local and increases for each admitted sequence. CoordinateEpoch is
/// seat-local and increases when the layout or toolbar coordinate origin changes. IsBoundary marks wl_touch.frame; immediate down/up
/// frames have it false. An empty boundary can flush motion staged before a transition. Samples may be retained after dispatch.
/// </summary>
public sealed record TouchFrame( long Timestamp, long Sequence, long CoordinateEpoch, ImmutableArray<TouchSample> Changes, Modifiers Mods,
    bool IsBoundary ) : InputEvent( Timestamp );

/// <summary>
/// An immediate ending, independent of wl_touch.frame. PointerRemains includes mouse or tablet hover. PageEdge settles the stroke at its
/// last emitted position; all other reasons abandon it. Sequence identifies the admitted sequence being ended.
/// SurfaceRetargeted settles the view gesture and preserves its spent physical contacts until every finger lifts.
/// </summary>
public sealed record TouchCanceled( long Timestamp, long Sequence, TouchCancelReason Reason, bool PointerRemains,
    Modifiers Mods = Modifiers.None ) : InputEvent( Timestamp );
