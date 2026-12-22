using Microsoft.Extensions.Logging;
using SharpMarker.Services.Diagnostics;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace SharpMarker.App;

internal sealed partial class ShowingLifecycle
{
    /// <summary>After the overlay's step: an overlay that asked to close stops a launch without the daemon, and hides the daemon's.</summary>
    internal void OverlayStepped( )
    {
        var overlay = Overlay!;
        if ( !overlay.ExitRequested )
        {
            return;
        }

        var reason = overlay.ExitReason;
        var level = overlay.Failed ? LogLevel.Warning : LogLevel.Information;
        if ( overlay.Failed && State.IsAwaited )
        {
            _hooks.Notices.Closed( reason );
        }

        if ( !_daemonMode )
        {
            if ( !Stopped )
            {
                _logger.Log( level, "Overlay closed: {Reason}.", reason );
            }

            Failed |= overlay.Failed;
            Transition( new ShowingEvent.StopAsked( ) );
        }
        else
        {
            if ( Current is not ShowingState.HideQueued )
            {
                DropCommands( ReceivedCommandRefusal.Hidden );
                _logger.Log( level, "Overlay closed: {Reason}; hiding the daemon until its next activation.", reason );
            }

            Transition( new ShowingEvent.ExitAsked( ) );
        }
    }

    /// <summary>
    /// The Exit effect hides the daemon at the end of the step, and stops a launch without it. A showing is no longer wanted, so a show
    /// asked later in the same step cancels the exit, as it cancels a hide.
    /// </summary>
    private void ExitShowing( )
    {
        if ( _daemonMode )
        {
            Transition( new ShowingEvent.ExitAsked( ) );
        }
        else
        {
            Transition( new ShowingEvent.StopAsked( ) );
        }
    }

    private void ApplyLifecycleAction( )
    {
        var queued = Current;
        Transition( ShowingEvent.Applied.Step );
        if ( Stopped )
        {
            return;
        }

        if ( queued is ShowingState.ShowQueued )
        {
            TryShowOverlay( );
        }
        else if ( queued is ShowingState.HideQueued hiding )
        {
            // What the reopening opens with survives the hide's cleanup: its passthrough, drawing and commands.
            Hide( hiding.Reopen, hiding.CountTourHide );
            if ( hiding.Reopen )
            {
                TryShowOverlay( );
            }
        }
    }

    /// <summary>
    /// Hides the overlay: the output lookup ends, failures wait for the next showing, the surface goes before anything else, and what the next
    /// showing would have opened with is dropped. Then the rest of the application hides, with whether a showing owned the session.
    /// </summary>
    internal void Hide( ) => Hide( reopening: false );

    /// <summary>
    /// Hides the overlay. What the next showing opens with is dropped, except its activation token, which a hide has always left; when
    /// <paramref name="reopening"/>, a showing follows the hide and keeps the rest too, except a frozen opening, which a hide always ends.
    /// </summary>
    private void Hide( bool reopening, bool countTourHide = true )
    {
        var chipOnly = _controller.QuestionChipOnly && Overlay?.HasActivated != true;
        _questions?.Hiding( reopening );

        CancelOutputLookup( );

        // Remove the surface before model cleanup or file publication; neither may hold the compositor hostage.
        RecordActivation( sessionOwned: Overlay?.HasActivated == true );
        Overlay?.Dispose( );
        Transition( new ShowingEvent.OverlayGone( ) );
        _controller.EndQuestionChipShowing( );
        Drawing.ResetForShowingEnd( reopening );
        if ( !reopening )
        {
            DropCommands( ReceivedCommandRefusal.Hidden );
        }

        _pending = reopening ? _pending with { Frozen = false } : PendingShowing.None with { ActivationToken = _pending.ActivationToken };
        if ( !chipOnly )
        {
            _hooks.Hidden( _hasActivated, countTourHide );
        }
    }
}
