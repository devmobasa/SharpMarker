using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.App;

internal sealed partial class DesktopIntegration
{
    private void HandleActivation( ActivationRequested received )
    {
        var request = received.Request;
        var stopped = _host.Stopped;
        var blocked = request.Control == DaemonControl.ExecuteCommand && !_host.Config.Daemon.AllowRemoteControl;
        var kept = request.Control == DaemonControl.Yield && !_showing.CanYield( );
        // Claim the request before changing the showing. An owner decision can expire in the queue.
        if ( received.DispatchDecision?.TryDecide( !stopped && !blocked && !kept ) == false || kept )
        {
            return;
        }

        _receipts.Receive( ReceivedCommandSource.ActivationSocket, request.CommandName ?? ControlName( request.Control ) );
        try
        {
            if ( received.Rejected )
            {
                _receipts.RefuseReceipt( ReceivedCommandRefusal.UnknownCommand );

                return;
            }

            if ( stopped )
            {
                _receipts.RefuseReceipt( ReceivedCommandRefusal.Stopping );

                return;
            }

            if ( blocked )
            {
                var feedback = _host.LanguageText.Runtime.Feedback;
                _receipts.RefuseReceipt( feedback.Results[ResultTextKey.RemoteControlDisabled] );

                return;
            }

            DispatchActivation( request );
        }
        finally
        {
            _receipts.Receiving = 0;
        }
    }

    /// <summary>Runs a request from <c>--do</c> or <c>--ask</c>. A command gets a receipt; a question is not a command.</summary>
    internal void HandleRemote( RemoteAsked received )
    {
        if ( received.Request is { Kind: RemoteRequestKind.Command, Command: { } command } )
        {
            _receipts.ReceiveRemote( command );
        }

        try
        {
            _showing.RequestRemoteCommand( received );
        }
        finally
        {
            _receipts.Receiving = 0;
        }
    }

    private void DispatchActivation( ControlRequest request )
    {
        switch ( request.Control )
        {
            case DaemonControl.ExecuteCommand:
                _showing.RequestCommand( request.CommandName!, fromActivationSocket: true );

                break;
            case DaemonControl.Stop or DaemonControl.Yield:
                _showing.Stop( );

                break;
            default:
                _showing.Control( ActivationControl( request ) );

                break;
        }
    }

    private OwnerResult ActivationControl( ControlRequest request ) => request.Control switch
    {
        DaemonControl.Toggle => new ToggleRequested( _time.GetTimestamp( ) ),
        DaemonControl.DrawOn => new DrawRequested( DrawAction.Press, request.ClientTime ),
        DaemonControl.DrawOff => new DrawRequested( DrawAction.Release, request.ClientTime ),
        DaemonControl.DrawToggle => new DrawRequested( DrawAction.Toggle ),
        DaemonControl.DrawStroke => new DrawRequested( DrawAction.Stroke ),
        DaemonControl.ToggleFrozen => new ToggleRequested( _time.GetTimestamp( ), Frozen: true ),
        DaemonControl.TogglePassthrough => new PassthroughRequested( ),
        _ => new ShowRequested( )
    };

    private static string ControlName( DaemonControl control ) => control switch
    {
        DaemonControl.Show => "show",
        DaemonControl.Toggle => "toggle",
        DaemonControl.Stop => "stop",
        DaemonControl.Yield => "yield",
        DaemonControl.DrawOn => "draw_on",
        DaemonControl.DrawOff => "draw_off",
        DaemonControl.DrawToggle => CommandNames.PassthroughDrawToggle,
        DaemonControl.DrawStroke => CommandNames.PassthroughDrawStroke,
        DaemonControl.ToggleFrozen => "toggle_frozen",
        DaemonControl.TogglePassthrough => CommandNames.TogglePassthrough,
        _ => "unknown"
    };

    private void AnswerCommandHistory( CommandHistoryRequest request )
    {
        if ( request.Clear )
        {
            _receipts.Clear( );
        }

        var toggle = Shortcuts?.ToggleState ?? new( false, _host.Config.Daemon.ToggleShortcut ?? ToggleShortcut.Default, null );
        if ( request.ShortcutOnly )
        {
            request.Complete( [], toggleShortcut: toggle );

            return;
        }

        request.Complete( request.PerformanceOnly ? [] : _receipts.Snapshot( ), _performance.Snapshot( ), toggle );
    }
}
