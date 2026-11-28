using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Interaction.Canvas;

/// <summary>
/// What the canvas's pointer is doing (state-machine review, interaction editing 5): nothing; an edit a press began, such as a stroke, a
/// shape or a selection's move, with the button that holds it once the press has bound it; a held button whose edit ended before its
/// release, as a bend finished before a style change, whose other presses are swallowed until that release; a pan of the zoomed view with
/// the middle button; or a board moved by a drag with Space held. <see cref="After"/> is its only transition. A freeform polygon's draft, the
/// laser's ink and the tool the last press resolved to stay beside it, since a pan can go on while a draft is open and ink fades by itself.
/// A pair that cannot happen is ignored and leaves the state as it was, never thrown, since a throw on the owner thread hides the overlay.
/// A pan and a board's move keep where the pointer last was, which every motion moves without a new value, so motion allocates nothing.
/// </summary>
internal abstract class CanvasGesture
{
    private CanvasGesture( )
    {
    }

    internal static readonly CanvasGesture None = new Idle( );

    internal CanvasGesture After( CanvasGestureEvent change ) => (this, change.Kind) switch
    {
        (_, CanvasGestureChange.Canceled ) => None,
        (Idle, CanvasGestureChange.Began ) when change.Session is { } session => new Edit( session ),
        (Idle, CanvasGestureChange.PanBegan ) => new Pan( change.Point ),
        (Pan, CanvasGestureChange.PanBegan ) => new Pan( change.Point ),
        (Pan, CanvasGestureChange.PanEnded ) => None,
        (Idle, CanvasGestureChange.BoardMoveBegan ) => new BoardMove( change.Point ),
        (Edit { Button: null } edit, CanvasGestureChange.Bound ) when change.Button is { } button => new Edit( edit.Session, button ),
        (Edit edit, CanvasGestureChange.Released ) when edit.Button == change.Button => None,
        (Held held, CanvasGestureChange.Released ) when held.Button == change.Button => None,
        (BoardMove, CanvasGestureChange.Released ) => None,
        (Edit { Button: { } button }, CanvasGestureChange.BendFinished ) => new Held( button ),
        (Edit { Button: null }, CanvasGestureChange.BendFinished ) => None,
        (Pan pan, CanvasGestureChange.Moved ) => pan.MovedTo( change.Point ),
        (BoardMove board, CanvasGestureChange.Moved ) => board.MovedTo( change.Point ),
        (Pan or BoardMove, CanvasGestureChange.ViewStopped ) => None,
        (BoardMove, CanvasGestureChange.SpaceReleased ) => None,
        _ => this
    };

    internal sealed class Idle : CanvasGesture;

    /// <summary>An edit a press began. Its button is null only between the press that began it and the binding that press makes.</summary>
    internal sealed class Edit( IEditSession session, MouseButton? button = null ) : CanvasGesture
    {
        internal IEditSession Session { get; } = session;

        internal MouseButton? Button { get; } = button;
    }

    internal sealed class Held( MouseButton button ) : CanvasGesture
    {
        internal MouseButton Button { get; } = button;
    }

    internal sealed class Pan( Point2 last ) : CanvasGesture
    {
        internal Point2 Last { get; private set; } = last;

        internal Pan MovedTo( Point2 point )
        {
            Last = point;

            return this;
        }
    }

    internal sealed class BoardMove( Point2 last ) : CanvasGesture
    {
        internal Point2 Last { get; private set; } = last;

        internal BoardMove MovedTo( Point2 point )
        {
            Last = point;

            return this;
        }
    }
}

internal enum CanvasGestureChange
{
    Began,
    Bound,
    Released,
    BendFinished,
    PanBegan,
    PanEnded,
    BoardMoveBegan,
    Moved,
    SpaceReleased,
    ViewStopped,
    Canceled
}

/// <summary>One event for <see cref="CanvasGesture.After"/>, with the session, button or point it carries.</summary>
internal readonly record struct CanvasGestureEvent( CanvasGestureChange Kind, IEditSession? Session = null, MouseButton? Button = null, Point2 Point = default )
{
    internal static CanvasGestureEvent Began( IEditSession session ) => new( CanvasGestureChange.Began, Session: session );

    internal static CanvasGestureEvent Bound( MouseButton button ) => new( CanvasGestureChange.Bound, Button: button );

    internal static CanvasGestureEvent Released( MouseButton button ) => new( CanvasGestureChange.Released, Button: button );

    internal static CanvasGestureEvent PanBegan( Point2 point ) => new( CanvasGestureChange.PanBegan, Point: point );

    internal static CanvasGestureEvent BoardMoveBegan( Point2 point ) => new( CanvasGestureChange.BoardMoveBegan, Point: point );

    internal static CanvasGestureEvent Moved( Point2 point ) => new( CanvasGestureChange.Moved, Point: point );

    internal static readonly CanvasGestureEvent BendFinished = new( CanvasGestureChange.BendFinished );

    internal static readonly CanvasGestureEvent PanEnded = new( CanvasGestureChange.PanEnded );

    internal static readonly CanvasGestureEvent SpaceReleased = new( CanvasGestureChange.SpaceReleased );

    internal static readonly CanvasGestureEvent ViewStopped = new( CanvasGestureChange.ViewStopped );

    internal static readonly CanvasGestureEvent Canceled = new( CanvasGestureChange.Canceled );
}
