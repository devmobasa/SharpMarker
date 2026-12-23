using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

internal sealed partial class ShowingLifecycle
{
    private long _nextShowing;

    private Task _outputLookupWork = Task.CompletedTask;

    /// <summary>
    /// The output a launch without the daemon opens on, when no output is preferred: asked of the compositor at start, so the answer comes
    /// while the session is restored. A daemon asks at each showing instead.
    /// </summary>
    internal static Task<string?>? StartOutputLookup( bool daemon, AppConfig config, TimeProvider time ) =>
        !daemon && config.Overlay.PreferredOutput is null ? new ActiveOutputLocator( time ).FindAsync( ) : null;

    private void BeginOutputLookup( )
    {
        CancelOutputLookup( );
        var showing = ++_nextShowing;
        var cancellation = new CancellationTokenSource( );
        Transition( new ShowingEvent.LookupStarted( showing, cancellation ) );
        var stop = cancellation.Token;
        var lookup = Task.Run( ( ) => FindOutputAsync( showing, stop ) );
        _outputLookupWork = _outputLookupWork.IsCompleted ? lookup : Task.WhenAll( _outputLookupWork, lookup );
    }

    private async Task FindOutputAsync( long showing, CancellationToken stop )
    {
        string? output = null;
        Exception? failure = null;
        try
        {
            output = await new ActiveOutputLocator( _time )
                .FindAsync( stop )
                .ConfigureAwait( false );
        }
        catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
        {
            return;
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            failure = error;
        }

        _completions.Post( new FocusedOutputFound( showing, output, failure ) );
    }

    private void CompleteOutputLookup( FocusedOutputFound found )
    {
        if ( Current is not ShowingState.FindingOutput finding || finding.Id != found.Showing )
        {
            return;
        }

        // A showing finding its output has no show or hide queued: a request that would queue one leaves it, and its writer ends the lookup.
        CancelOutputLookup( );
        if ( Stopped )
        {
            return;
        }

        if ( !_controller.QuestionChipOnly && TryRefuseBusyShowing( ) )
        {
            return;
        }

        if ( found.Failure is { } failure )
        {
            _logger.LogWarning( failure, "Focused output lookup failed; opening on the default output." );
        }

        _output = _host.Config.Overlay.PreferredOutput ?? found.Output;
        TryShow( CreateOverlay );
    }

    /// <summary>Cancels the lookup a pending show waits for; its answer, if it still comes, is ignored.</summary>
    internal void CancelOutputLookup( )
    {
        if ( Current is ShowingState.FindingOutput )
        {
            Transition( new ShowingEvent.LookupCancelled( ) );
        }
    }

    private bool TryRefuseBusyShowing( )
    {
        if ( _controller.State.Operations.Holding( OperationHold.Overlay ) is not { } operation )
        {
            return false;
        }

        // Everything the refused showing carried goes with it, as a hide drops it: a later showing must not inherit its drawing, held
        // press or one-time activation token, and its queued commands are refused.
        _logger.LogInformation( "Show overlay refused by operation {Operation} ({Kind}).", operation.Id.Value, OperationSpecs.For( operation.Slot ).Name );
        var busy = OperationBusyReason( _controller.UiText );
        DropCommands( remote => OperationBusyReason( remote?.ReplyText( _controller.UiText ) ?? _controller.UiText ) );
        _pending = PendingShowing.None;
        Drawing.ResetForShowingEnd( reopening: false );

        // No overlay shows the notice, so the desktop tells it, as it tells a tray link's refusal.
        _controller.Tell( busy );
        if ( Overlay is null )
        {
            _hooks.Notices.Refused( busy );
        }

        return true;
    }

    /// <summary>
    /// A hide would close the Settings window the overlay opened, with whatever is unsaved in it, so a toggle is refused while it is open, as
    /// one is while Settings holds a hidden overlay. The overlay is unmapped behind Settings, so the desktop tells the notice.
    /// </summary>
    private bool TryRefuseEndingSettings( )
    {
        if ( !_controller.State.Operations.IsBusy( OperationSlot.Configurator ) )
        {
            return false;
        }

        _logger.LogInformation( "Hide refused while Settings is open." );
        var busy = OperationBusyReason( _controller.UiText );
        _controller.Tell( busy );
        _hooks.Notices.Refused( busy );

        return true;
    }

    private string OperationBusyReason( UiText text )
    {
        if ( _controller.State.Operations.Holding( OperationHold.Overlay ) is { } operation )
        {
            return text.AppNotices.OperationBlocked( text.Activity.Name( operation.Slot ) );
        }

        return text.AppNotices.OperationBusy;
    }
}
