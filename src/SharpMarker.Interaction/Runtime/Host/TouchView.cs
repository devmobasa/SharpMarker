using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// A two-finger view gesture's lease of the view: none; tracking the fingers, publishing each step; waiting for the desktop's pixels a
/// zoom past 100% needs, publishing nothing until they come; or lifted while they are still on their way. A pinch that begins while the
/// one before it settles on the same page takes over its capture and chains from it, so a cancel goes back to what that pinch settled
/// on. <see cref="After"/> is the only transition, and says besides what the gesture does: begin, ask for the pixels, show a view, tell
/// that the pixels did not come, cancel the capture, restore the view, or end the lease. A pair that does not apply leaves the state as
/// it was, since a throw on the owner thread hides the overlay. A step of the fingers moves the pending view and target in place, so
/// touch motion allocates nothing beyond the view it computes.
/// </summary>
internal abstract class TouchView
{
    private TouchView( )
    {
    }

    internal static readonly TouchView Inactive = new Idle( );

    internal TouchViewStep After( TouchViewEvent change ) => (this, change.Kind) switch
    {
        (Settling settling, TouchViewChange.Started ) when change.Start.Scene == settling.Lease.Scene => settling.Chained( change ),
        (Idle or Settling, TouchViewChange.Started ) => Fresh( change ),
        (Tracking tracking, TouchViewChange.Updated ) => tracking.Moved( change.Move ),
        (AwaitingPixels awaiting, TouchViewChange.Updated ) => awaiting.Moved( change.Move ),
        (Tracking tracking, TouchViewChange.CaptureAsked ) => new( tracking.Awaiting( change.Capture, tracking.Lease.UserHeld ) ),
        (Waiting waiting, TouchViewChange.CaptureRetired ) when change.HasPixels => waiting.Arrived( change.Frozen ),
        (Waiting waiting, TouchViewChange.CaptureRetired ) => new( Inactive, waiting.Told( ) | TouchViewWork.Finish ),
        (Tracking, TouchViewChange.Lifted ) => new( Inactive, TouchViewWork.Finish ),
        (Waiting waiting, TouchViewChange.Lifted ) => new( waiting.Lifted( ) ),
        (Waiting { ChainedFrom: { } target } waiting, TouchViewChange.Cancelled ) when waiting.Before.Zoom > 1 => new( waiting.Back( target ) ),
        (Holding holding, TouchViewChange.Cancelled ) => new( Inactive, holding.Cancels( ) | TouchViewWork.Restore | TouchViewWork.Finish ),
        (Holding holding, TouchViewChange.Revoked ) => new( Inactive, holding.Revoked( change.Stale ) ),
        (Holding { Lease.FailureReported: false } holding, TouchViewChange.FailureFound ) => new( holding.Reported( ), TouchViewWork.TellFailure ),
        _ => new( this )
    };

    /// <summary>A pinch with no lease before it, or after one on another page, leases the view as it shows now and moves it.</summary>
    private static TouchViewStep Fresh( TouchViewEvent change )
    {
        var start = change.Start;
        var lease = new TouchLease( start.Gesture, start.Scene, start.Board, start.Live, start.UserHeld, false );
        var tracking = new Tracking( lease, start.View, start.View, start.View.Zoom, false );

        return Begun( tracking.Moved( change.Move ) );
    }

    private static TouchViewStep Begun( TouchViewStep first ) => first with { Work = first.Work | TouchViewWork.Begin };

    /// <summary>The view a pinch shows: its pending view with the frozen pixels that show now, so pixels a completion installed reach it.</summary>
    private static Viewport Ready( Viewport pending, FrozenBackground? frozen ) => pending.Frozen == frozen ? pending : pending with { Frozen = frozen };

    private sealed class Idle : TouchView;

    /// <summary>
    /// A pinch holds the view: <see cref="Before"/> is the view it began from, <see cref="Pending"/> the view it moves to and
    /// <see cref="Target"/> the zoom the fingers ask for, which the snap at 100% can differ from.
    /// </summary>
    internal abstract class Holding( TouchLease lease, Viewport before, Viewport pending, double target ) : TouchView
    {
        internal TouchLease Lease { get; } = lease;

        internal Viewport Before { get; } = before;

        internal Viewport Pending { get; private set; } = pending;

        internal double Target { get; private set; } = target;

        /// <summary>The lease's capture is cancelled when the gesture asked for it itself.</summary>
        internal TouchViewWork Cancels( ) => this is Waiting { Borrowed: false } ? TouchViewWork.CancelCapture : TouchViewWork.None;

        /// <summary>The view is taken away: pixels a stale capture would bring are told lost, and the lease ends.</summary>
        internal TouchViewWork Revoked( bool stale )
        {
            var told = stale && this is Waiting ? Told( ) : TouchViewWork.None;

            return told | Cancels( ) | TouchViewWork.Finish;
        }

        /// <summary>A lost capture is told once per lease.</summary>
        internal TouchViewWork Told( ) => Lease.FailureReported ? TouchViewWork.None : TouchViewWork.TellFailure;

        /// <summary>The same pinch, its lost capture told.</summary>
        internal abstract Holding Reported( );

        /// <summary>The fingers moved: the zoom follows them, snapping to 100% near it, and the view follows the centroid.</summary>
        private protected void MoveTo( TouchMove move )
        {
            var target = Math.Clamp( Target * move.Scale, 1, Viewport.MaxZoom );
            var zoom = move.Scale == 1 ? Pending.Zoom : SnappedZoom( Pending.Zoom, target );
            Pending = Pending.TransformTouch( move.Previous, move.Centroid, zoom, Lease.Board && move.Pans );
            Target = target;
        }

        /// <summary>The pending view takes the frozen pixels that show now, and is shown.</summary>
        private protected Viewport Publish( FrozenBackground? frozen )
        {
            Pending = Ready( Pending, frozen );

            return Pending;
        }

        private static float SnappedZoom( float previous, double target )
        {
            if ( previous == 1 && target <= TouchThresholds.SnapExitZoom + TouchThresholds.SnapRoundingTolerance ||
                 target < TouchThresholds.SnapEnterZoom - TouchThresholds.SnapRoundingTolerance )
            {
                return 1;
            }

            return ( float ) target;
        }
    }

    /// <summary>The fingers move the view, each step shown; <see cref="Asked"/> says this lease has asked for its pixels.</summary>
    internal sealed class Tracking( TouchLease lease, Viewport before, Viewport pending, double target, bool asked )
        : Holding( lease, before, pending, target )
    {
        internal bool Asked { get; } = asked;

        /// <summary>
        /// A step: a zoom past 100% over the live desktop asks once per lease for its pixels, or takes the user's freeze still on its way;
        /// otherwise the step shows.
        /// </summary>
        internal TouchViewStep Moved( TouchMove move )
        {
            MoveTo( move );
            if ( IsCaptureNeeded( move.Frozen ) && move.UserCapture is { } borrowed )
            {
                return new( Awaiting( borrowed, true ) );
            }

            if ( IsCaptureNeeded( move.Frozen ) )
            {
                return new( new Tracking( Lease, Before, Pending, Target, true ), TouchViewWork.AskCapture );
            }

            return new( this, TouchViewWork.None, Publish( move.Frozen ) );
        }

        internal AwaitingPixels Awaiting( OperationId capture, bool borrowed ) => new( Lease, Before, Pending, Target, capture, borrowed, null );

        internal override Holding Reported( ) => new Tracking( Lease with { FailureReported = true }, Before, Pending, Target, Asked );

        private bool IsCaptureNeeded( FrozenBackground? frozen ) => !Asked && Pending.Zoom > 1 && Lease.Live && frozen is null;
    }

    /// <summary>
    /// The desktop's pixels are on their way as <see cref="Capture"/>, which the user's own freeze lent when <see cref="Borrowed"/>.
    /// <see cref="ChainedFrom"/> is the target the pinch before this one settled on, when this one chained from it.
    /// </summary>
    internal abstract class Waiting( TouchLease lease, Viewport before, Viewport pending, double target, OperationId capture, bool borrowed,
        double? chainedFrom ) : Holding( lease, before, pending, target )
    {
        internal OperationId Capture { get; } = capture;

        internal bool Borrowed { get; } = borrowed;

        internal double? ChainedFrom { get; } = chainedFrom;

        /// <summary>The pixels came: the view they were for shows, and a lifted pinch ends there.</summary>
        internal TouchViewStep Arrived( FrozenBackground? frozen )
        {
            var shown = Publish( frozen );
            if ( this is Settling )
            {
                return new( Inactive, TouchViewWork.Finish, shown );
            }

            return new( new Tracking( Lease, Before, shown, Target, true ), TouchViewWork.None, shown );
        }

        internal Settling Lifted( ) => new( Lease, Before, Pending, Target, Capture, Borrowed, ChainedFrom );

        /// <summary>A cancelled chained pinch goes back to what the pinch before it settled on, still waiting for the same pixels.</summary>
        internal Settling Back( double target ) => new( Lease, Before, Before, target, Capture, Borrowed, ChainedFrom );
    }

    /// <summary>The fingers move a view that waits for its pixels: nothing shows until they come.</summary>
    internal sealed class AwaitingPixels( TouchLease lease, Viewport before, Viewport pending, double target, OperationId capture, bool borrowed,
        double? chainedFrom ) : Waiting( lease, before, pending, target, capture, borrowed, chainedFrom )
    {
        internal TouchViewStep Moved( TouchMove move )
        {
            MoveTo( move );

            return new( this );
        }

        internal override Holding Reported( ) =>
            new AwaitingPixels( Lease with { FailureReported = true }, Before, Pending, Target, Capture, Borrowed, ChainedFrom );
    }

    /// <summary>The fingers lifted before the pixels came: the view the pinch settled on shows once they do.</summary>
    internal sealed class Settling( TouchLease lease, Viewport before, Viewport pending, double target, OperationId capture, bool borrowed,
        double? chainedFrom ) : Waiting( lease, before, pending, target, capture, borrowed, chainedFrom )
    {
        /// <summary>A pinch on the same page takes over this one's capture and begins from the view it settled on.</summary>
        internal TouchViewStep Chained( TouchViewEvent change )
        {
            var lease = Lease with { Gesture = change.Start.Gesture, Scene = change.Start.Scene };
            var awaiting = new AwaitingPixels( lease, Pending, Pending, Target, Capture, Borrowed, Target );

            return Begun( awaiting.Moved( change.Move ) );
        }

        internal override Holding Reported( ) =>
            new Settling( Lease with { FailureReported = true }, Before, Pending, Target, Capture, Borrowed, ChainedFrom );
    }
}

/// <summary>
/// What a lease of the view keeps from its first pinch to its last: the pinch it serves now on <paramref name="Scene"/>, whether that page
/// is a board and shows the live desktop, whether the user held a freeze when it began (a capture it asks for then is the user's to end),
/// and whether a lost capture has been told.
/// </summary>
internal sealed record TouchLease( long Gesture, SceneId Scene, bool Board, bool Live, bool UserHeld, bool FailureReported );

/// <summary>What the gesture does after a change of its lease, besides keeping the new state.</summary>
[Flags]
internal enum TouchViewWork
{
    None = 0,

    /// <summary>A pinch began: the view motion holds and touch zoom counts as used.</summary>
    Begin = 1,

    /// <summary>The desktop's pixels are asked for.</summary>
    AskCapture = 2,

    /// <summary>The user is told the pixels did not come.</summary>
    TellFailure = 4,

    /// <summary>The capture the gesture asked for is cancelled, unless another holder of the freeze still needs it.</summary>
    CancelCapture = 8,

    /// <summary>The view goes back to where the pinch began, on its own page.</summary>
    Restore = 16,

    /// <summary>The lease ends: the freeze it held is released, and the view motion and the board settle.</summary>
    Finish = 32
}

/// <summary>The lease after a change, what the gesture does besides, and the view it shows now, if any.</summary>
internal readonly record struct TouchViewStep( TouchView Next, TouchViewWork Work = TouchViewWork.None, Viewport? Shows = null );

internal enum TouchViewChange
{
    Started,
    Updated,
    CaptureAsked,
    CaptureRetired,
    Lifted,
    Cancelled,
    Revoked,
    FailureFound
}

/// <summary>
/// A pinch began on <paramref name="Scene"/>, which shows <paramref name="View"/>, is a board when <paramref name="Board"/> and shows the
/// live desktop when <paramref name="Live"/>, while the user holds a freeze when <paramref name="UserHeld"/>.
/// </summary>
internal readonly record struct TouchStart( long Gesture, SceneId Scene, Viewport View, bool Board, bool Live, bool UserHeld );

/// <summary>
/// The fingers moved from <paramref name="Previous"/> to <paramref name="Centroid"/> and scaled by <paramref name="Scale"/>;
/// <paramref name="Pans"/> says boards may move, <paramref name="Frozen"/> is the frozen desktop that shows, and
/// <paramref name="UserCapture"/> the user's freeze still on its way, if any.
/// </summary>
internal readonly record struct TouchMove( Point2 Previous, Point2 Centroid, float Scale, bool Pans, FrozenBackground? Frozen, OperationId? UserCapture );

/// <summary>
/// One event for <see cref="TouchView.After"/>, with what it carries: a start and its first move, a move, the capture asked for, whether
/// a retired capture's pixels show and the frozen desktop that shows, or whether a revoked lease's pixels went stale. A struct, so
/// touch motion allocates nothing for it.
/// </summary>
internal readonly record struct TouchViewEvent( TouchViewChange Kind )
{
    internal TouchStart Start { get; init; }

    internal TouchMove Move { get; init; }

    internal OperationId Capture { get; init; }

    internal bool HasPixels { get; init; }

    internal FrozenBackground? Frozen { get; init; }

    internal bool Stale { get; init; }

    internal static readonly TouchViewEvent Lifted = new( TouchViewChange.Lifted );

    internal static readonly TouchViewEvent Cancelled = new( TouchViewChange.Cancelled );

    internal static readonly TouchViewEvent FailureFound = new( TouchViewChange.FailureFound );

    internal static TouchViewEvent Started( TouchStart start, TouchMove first ) => new( TouchViewChange.Started ) { Start = start, Move = first };

    internal static TouchViewEvent Updated( TouchMove move ) => new( TouchViewChange.Updated ) { Move = move };

    internal static TouchViewEvent CaptureAsked( OperationId capture ) => new( TouchViewChange.CaptureAsked ) { Capture = capture };

    /// <summary>The capture retired; <paramref name="hasPixels"/> says its pixels show, as <paramref name="frozen"/>, on the lease's page.</summary>
    internal static TouchViewEvent CaptureRetired( bool hasPixels, FrozenBackground? frozen ) =>
        new( TouchViewChange.CaptureRetired ) { HasPixels = hasPixels, Frozen = frozen };

    /// <summary>The view was taken away; <paramref name="stale"/> when the pixels on their way can no longer be shown.</summary>
    internal static TouchViewEvent Revoked( bool stale ) => new( TouchViewChange.Revoked ) { Stale = stale };
}
