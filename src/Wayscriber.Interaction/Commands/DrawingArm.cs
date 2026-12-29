using Wayscriber.Domain;

namespace Wayscriber.Interaction.Commands;

/// <summary>
/// Passthrough's drawing request as its controller keeps it: off; drawing while a key is held; drawing until the user turns it off; or
/// drawing one action, with every history step there was when it was armed and whether a laser press on the canvas is under way. Every
/// request, stop and exit replaces the last with the next generation, so the release of an older held request never ends a newer one.
/// <see cref="After"/> is the only transition, and says besides what the controller does: stop drawing, or tell that the one action was
/// drawn. What one stroke keeps goes with it, so nothing of it outlives the arm. A pair that does not apply leaves the arm as it was.
/// </summary>
internal abstract record DrawingArm( long Generation )
{
    internal static readonly DrawingArm None = new Off( 0 );

    private long Next => Generation + 1;

    internal DrawingStep After( DrawingEvent change ) => (this, change) switch
    {
        (_, DrawingEvent.HeldRequested held ) => new( new Held( Next, held.FocusDeadline ) ),
        (_, DrawingEvent.StickyRequested ) => new( new Sticky( Next ) ),
        (OneStroke stroke, DrawingEvent.StrokeArmed armed ) => new( new OneStroke( Next, armed.Base, stroke.LaserDown ) ),
        (_, DrawingEvent.StrokeArmed armed ) => new( new OneStroke( Next, armed.Base, false ) ),
        (Held, DrawingEvent.Released released ) when released.Generation == Generation => new( new Off( Next ), DrawingWork.Stop ),
        (_, DrawingEvent.Stopped ) => new( new Off( Next ), DrawingWork.Stop ),
        (_, DrawingEvent.Left ) => new( new Off( Next ) ),
        (OneStroke stroke, DrawingEvent.LaserPressed pressed ) => new( stroke with { LaserDown = pressed.OnCanvas } ),
        (OneStroke stroke, DrawingEvent.LaserOff ) when stroke.LaserDown => new( stroke with { LaserDown = false } ),
        (OneStroke { LaserDown: true }, DrawingEvent.LaserReleased ) => new( new Off( Next ), DrawingWork.StrokeDrawn ),
        (OneStroke stroke, DrawingEvent.Settled settled ) when !stroke.Base.Contains( settled.Last ) => new( new Off( Next ), DrawingWork.StrokeDrawn ),
        _ => new( this )
    };

    /// <summary>No drawing: input reaches the desktop once nothing on the overlay still holds it.</summary>
    internal sealed record Off( long Generation ) : DrawingArm( Generation );

    /// <summary>Drawing while a key is held, with a deadline for the first keyboard enter when the source sets one.</summary>
    internal sealed record Held( long Generation, long? FocusDeadline = null ) : DrawingArm( Generation );

    /// <summary>Drawing until the user turns it off.</summary>
    internal sealed record Sticky( long Generation ) : DrawingArm( Generation );

    /// <summary>
    /// Drawing one action: <paramref name="Base"/> holds every history step there was when it was armed, so a step in none of them is the
    /// action, and <paramref name="LaserDown"/> says a laser press on the canvas is under way, whose release is the action too.
    /// </summary>
    internal sealed record OneStroke( long Generation, IReadOnlySet<HistoryStep> Base, bool LaserDown ) : DrawingArm( Generation );
}

/// <summary>The arm after a change, and what the controller does besides.</summary>
internal readonly record struct DrawingStep( DrawingArm Next, DrawingWork Work = DrawingWork.None );

/// <summary>What the passthrough controller does after a change of its drawing request.</summary>
internal enum DrawingWork
{
    None,

    /// <summary>Drawing stopped: text being typed is kept, and input passes through once nothing still holds it.</summary>
    Stop,

    /// <summary>The one action was drawn: input passes through again, and the user is told.</summary>
    StrokeDrawn
}

/// <summary>What happens to passthrough's drawing request.</summary>
internal abstract record DrawingEvent
{
    internal static readonly DrawingEvent Hold = new HeldRequested( );

    internal static readonly DrawingEvent Stick = new StickyRequested( );

    internal static readonly DrawingEvent Stop = new Stopped( );

    internal static readonly DrawingEvent Leave = new Left( );

    internal static readonly DrawingEvent LaserUp = new LaserReleased( );

    internal static readonly DrawingEvent NotLaser = new LaserOff( );

    /// <summary>A held key asks for drawing until its release.</summary>
    internal sealed record HeldRequested( long? FocusDeadline = null ) : DrawingEvent;

    /// <summary>The toggle asks for drawing until it is turned off.</summary>
    internal sealed record StickyRequested : DrawingEvent;

    /// <summary>One action is armed; <see cref="Base"/> holds every history step there is now.</summary>
    internal sealed record StrokeArmed( IReadOnlySet<HistoryStep> Base ) : DrawingEvent;

    /// <summary>The held key of the request of <see cref="Generation"/> was released, or its source can no longer deliver the release.</summary>
    internal sealed record Released( long Generation ) : DrawingEvent;

    /// <summary>The toggle, the chip or Escape stopped drawing.</summary>
    internal sealed record Stopped : DrawingEvent;

    /// <summary>Passthrough ended, however it ended.</summary>
    internal sealed record Left : DrawingEvent;

    /// <summary>The primary button went down with the laser on, on the canvas or on something over it.</summary>
    internal sealed record LaserPressed( bool OnCanvas ) : DrawingEvent;

    /// <summary>The primary button went up with the laser on.</summary>
    internal sealed record LaserReleased : DrawingEvent;

    /// <summary>An input arrived while the laser is not on.</summary>
    internal sealed record LaserOff : DrawingEvent;

    /// <summary>No gesture or text is under way, and <see cref="Last"/> is the latest history step of the page shown.</summary>
    internal sealed record Settled( HistoryStep Last ) : DrawingEvent;
}
