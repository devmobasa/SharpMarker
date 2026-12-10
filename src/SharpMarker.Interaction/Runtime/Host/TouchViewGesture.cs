using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// A view gesture's capture lease and unpublished view while pixels are pending. SceneCommands owns this lifetime independently of the
/// pointer capture: promotion has already retired that press. Board place is published only when this lifetime settles. The lease is
/// <see cref="DesktopFreeze.Touch"/>, which <see cref="Change"/> alone assigns; the freeze reads it as its touch holder.
/// </summary>
internal sealed class TouchViewGesture( InteractionRuntime owner )
{
    private AppState State => owner.State;

    internal bool Active => State.Freeze.Touch is TouchView.Holding;

    /// <summary>A lifted pinch may still own pending pixels; a tap's history command retires that lease before reading history.</summary>
    internal bool AwaitingSettlement => State.Freeze.Touch is TouchView.Settling;

    internal float? PendingZoom => State.Freeze.Touch is TouchView.Waiting waiting ? waiting.Pending.Zoom : null;

    internal Outcome Handle( ViewGestureEvent input ) => input switch
    {
        ViewGestureStarted started => Start( started ),
        ViewGestureUpdated updated when IsCurrent( updated.Gesture ) => Update( updated ),
        ViewGestureEnded ended when IsCurrent( ended.Gesture ) => End( ended.Reason ),
        _ => Outcome.Consumed
    };

    private bool IsCurrent( long gesture ) => State.Freeze.Touch is TouchView.Holding holding && holding.Lease.Gesture == gesture;

    private Outcome Update( ViewGestureUpdated updated )
    {
        var move = Move( updated.PreviousCentroid, updated.Centroid, updated.Scale );

        return Change( TouchViewEvent.Updated( move ) );
    }

    private Outcome Start( ViewGestureStarted input )
    {
        var command = State.Viewport.Zoom >= Viewport.MaxZoom ? CommandNames.ZoomOut : CommandNames.ZoomIn;
        var availability = owner.Availability( command, null, owner.UiText );
        if ( !availability.Available )
        {
            State.Notices.Tell( availability.Text ?? owner.UiText.Refusals.Reasons[availability.Reason] );

            return Outcome.Consumed;
        }

        var backdrop = State.Backdrop;
        var start = new TouchStart( input.Gesture, State.Scene.Id, State.Viewport, backdrop.Board is not null, backdrop.IsLive, State.Freeze.HeldByUser );
        var first = Move( input.PreviousCentroid, input.Centroid, input.Scale );

        return Change( TouchViewEvent.Started( start, first ) );
    }

    /// <summary>A step of the fingers, with what the view's owner shows now: whether boards pan, the frozen desktop, the user's capture.</summary>
    private TouchMove Move( Point2 previous, Point2 centroid, float scale ) =>
        new( previous, centroid, scale, State.Config.Boards.PanEnabled, State.Viewport.Frozen, UserCapture( ) );

    /// <summary>The user's freeze still on its way, which a pinch that needs pixels takes over rather than asking again.</summary>
    private OperationId? UserCapture( ) => State.Freeze is { HeldByUser: true, Capturing: true, PendingCapture: { } capture } ? capture : null;

    /// <summary>Called after completions and deadlines, including failure or retirement of this gesture's capture identity.</summary>
    internal Outcome Settle( )
    {
        if ( State.Freeze.Touch is not TouchView.Waiting waiting || State.Operations.TrySlot( waiting.Capture, out _ ) )
        {
            return Outcome.Ignored;
        }

        return Change( TouchViewEvent.CaptureRetired( HasPixels( waiting ), State.Viewport.Frozen ) );
    }

    /// <summary>The retired capture's pixels show on the lease's page: nothing captures any more, and the frozen desktop is there.</summary>
    private bool HasPixels( TouchView.Waiting waiting ) =>
        !State.Freeze.Capturing && State.Viewport.Frozen is not null && State.Scene.Id == waiting.Lease.Scene;

    internal Outcome End( ViewGestureEndReason reason )
    {
        if ( State.Freeze.Touch is not TouchView.Holding holding )
        {
            return Outcome.Ignored;
        }

        return Change( Ending( reason, holding ) );
    }

    /// <summary>How a pinch ends: cancelled with Escape or by the recognizer, revoked by an owner that takes the view, or lifted.</summary>
    private TouchViewEvent Ending( ViewGestureEndReason reason, TouchView.Holding holding ) => reason switch
    {
        ViewGestureEndReason.Canceled or ViewGestureEndReason.Escape => TouchViewEvent.Cancelled,
        ViewGestureEndReason.Epoch or ViewGestureEndReason.OwnerChanged or ViewGestureEndReason.Hidden or ViewGestureEndReason.Command =>
            TouchViewEvent.Revoked( IsStale( reason, holding ) ),
        _ => TouchViewEvent.Lifted
    };

    /// <summary>Pixels on their way can no longer be shown after a new epoch, or when another owner took the view on another page.</summary>
    private bool IsStale( ViewGestureEndReason reason, TouchView.Holding holding ) =>
        reason == ViewGestureEndReason.Epoch || reason == ViewGestureEndReason.OwnerChanged && State.Scene.Id != holding.Lease.Scene;

    internal bool TryReportCaptureFailure( string? message = null )
    {
        if ( !Active )
        {
            return false;
        }

        Change( TouchViewEvent.FailureFound, message );

        return true;
    }

    /// <summary>
    /// The only writer of the lease: takes the change, then does what it says, in this order: tell the failure, begin, show a view, ask
    /// for the pixels, or cancel the capture, restore the view and end the lease.
    /// </summary>
    private Outcome Change( TouchViewEvent change, string? failure = null )
    {
        var before = State.Freeze.Touch;
        var step = before.After( change );
        State.Freeze.Touch = step.Next;
        if ( step.Work.HasFlag( TouchViewWork.TellFailure ) )
        {
            State.Notices.Tell( failure ?? owner.UiText.RuntimeNotices.DesktopFreezeTimedOutTryAgain );
        }

        if ( step.Work.HasFlag( TouchViewWork.Begin ) )
        {
            Begin( );
        }

        if ( step.Shows is { } view )
        {
            owner.ChangeView( view );
        }

        if ( step.Work.HasFlag( TouchViewWork.AskCapture ) )
        {
            return AskCapture( );
        }

        if ( !step.Work.HasFlag( TouchViewWork.Finish ) || before is not TouchView.Holding holding )
        {
            return Outcome.Consumed;
        }

        return EndLease( holding, step.Work );
    }

    private void Begin( )
    {
        owner.ViewMotion.BeginHeld( );
        owner.Onboarding.Learn( DiscoveryTip.TouchGestures );
        owner.CanvasView.NoteZoomUse( );
    }

    private Outcome AskCapture( )
    {
        var outcome = owner.Scenes.RequestZoomCapture( forTouchGesture: true );
        foreach ( var effect in outcome.Effects )
        {
            if ( effect is CaptureBackground capture )
            {
                Change( TouchViewEvent.CaptureAsked( capture.Operation ) );
            }
        }

        return outcome;
    }

    /// <summary>The lease <paramref name="holding"/> ended: its capture is cancelled and its view restored when the change says so.</summary>
    private Outcome EndLease( TouchView.Holding holding, TouchViewWork work )
    {
        var canceled = CancelOwnedCapture( holding, work );
        if ( work.HasFlag( TouchViewWork.Restore ) && State.Scene.Id == holding.Lease.Scene )
        {
            owner.ChangeView( holding.Before with { Frozen = holding.Before.Frozen ?? State.Viewport.Frozen } );
        }

        return canceled.Combine( Finish( holding ) );
    }

    /// <summary>Cancels the capture the lease asked for itself, unless the change keeps it or another holder of the freeze still needs it.</summary>
    private Outcome CancelOwnedCapture( TouchView.Holding holding, TouchViewWork work )
    {
        if ( !work.HasFlag( TouchViewWork.CancelCapture ) || holding is not TouchView.Waiting waiting || IsKeptOrGone( waiting.Capture ) )
        {
            return Outcome.Ignored;
        }

        var ids = State.Freeze.CancelCapture( );

        return new( true, [.. ids.Select( id => ( Effect ) new CancelOperation( id ) )] );
    }

    /// <summary>Another holder of the freeze still needs the capture, or it has already retired.</summary>
    private bool IsKeptOrGone( OperationId capture ) =>
        State.Freeze.IsHeld( FreezeHolders.User | FreezeHolders.Picker | FreezeHolders.Blur ) || !State.Operations.TrySlot( capture, out _ );

    private Outcome Finish( TouchView.Holding holding )
    {
        State.Freeze.ReleaseUnheld( );
        owner.ViewMotion.Settle( );
        if ( State.Scene.Id == holding.Lease.Scene )
        {
            owner.Scenes.SettleBoard( );
        }

        return State.Viewport.Frozen is null && !State.Freeze.HeldByUser ? Outcome.With( new ClearFrozenAsset( ) ) : Outcome.Consumed;
    }
}
