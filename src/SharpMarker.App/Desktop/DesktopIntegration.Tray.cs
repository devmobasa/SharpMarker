using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Tray;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.App;

internal sealed partial class DesktopIntegration
{
    private StatusNotifierTray? _tray;

    private readonly TrayMenuModel _trayMenu = new( );

    internal void StartTray( )
    {
        if ( _daemonMode && _host.Config.Daemon.Tray && !_launch.NoTray )
        {
            _tray = new( Environment.GetEnvironmentVariable( ConfigTokens.EnvironmentNames.DBUSSESSIONBUSADDRESS ), TrayMenu( ),
                action => _completions.Post( new TrayRequested( action ) ), _logger );
        }
    }

    private void PublishTray( ) => _tray?.Publish( TrayMenu( ) );

    private TraySnapshot TrayMenu( ) => _trayMenu.Capture( _controller, _host.Overlay is not null, _host.LanguageText.Tray, AvailableRelease );

    private void HandleTray( TrayAction action )
    {
        _receipts.Receive( ReceivedCommandSource.Tray, action.Command );
        try
        {
            DispatchTray( action );
        }
        finally
        {
            _receipts.Receiving = 0;
        }
    }

    private void DispatchTray( TrayAction action )
    {

        if ( _host.Stopped )
        {
            _receipts.RefuseReceipt( ReceivedCommandRefusal.Stopping );

            return;
        }

        // Shutdown uses the usual settlement, save and recovery path even while another interaction owns input.
        if ( action.Command == TrayActionNames.Stop )
        {
            _host.Handle( new StopRequested( ) );

            return;
        }

        if ( !TrayMenuModel.Ready( _controller ) )
        {
            RefuseTray( action.Command );

            return;
        }

        if ( TrayMenuModel.RunsInOverlay( action.Command ) )
        {
            _showing.RequestCommand( action.Command );
        }
        else if ( IsTrayLink( action.Command ) )
        {
            OpenTrayLink( action.Command );
        }
        else if ( action.Command == TrayActionNames.Toggle )
        {
            _showing.Toggle( new( _time.GetTimestamp( ) ) );
        }
        else if ( action.Command == CommandNames.TogglePassthrough )
        {
            _showing.Passthrough( );
        }
        else if ( action.Command != CommandNames.ToggleFreeze || _host.Overlay is not null )
        {
            RunTrayCommand( action );
        }

        _host.Overlay?.RequestFrame( );
    }

    /// <summary>
    /// A gesture, typing, a modal panel or a foreground operation such as an opening link refuses the tray. A link reports it as its other
    /// refusals, so a hidden overlay says it in a desktop notification.
    /// </summary>
    private void RefuseTray( string command )
    {
        var busy = _controller.UiText.AppNotices.TrayBusy;
        _receipts.RefuseReceipt( busy );
        if ( IsTrayLink( command ) )
        {
            ReportTrayLink( command, busy );

            return;
        }

        _controller.Tell( busy );
        _host.Overlay?.RequestFrame( );
    }

    private void RunTrayCommand( TrayAction action )
    {
        _receipts.ObserveCommandRefusal( action.Command, action.Value );
        if ( _host.Overlay is null &&
             _controller.State.Viewport.Zoom > 1 &&
             action is { Command: CommandNames.SwitchBoard, Value: BoardId target } &&
             target != _controller.State.Session.Document.ActiveBoard.Id &&
             _controller.State.Session.Document.FindBoard( target ) is not null &&
             _controller.Availability( action.Command, action.Value )
                 .Available )
        {
            foreach ( var effect in _controller.Execute( CommandNames.ResetZoom )
                         .Effects )
            {
                _host.Effects( effect );
            }
        }

        foreach ( var effect in _controller.Execute( action.Command, action.Value )
                     .Effects )
        {
            _host.Effects( effect );
        }

        if ( action is { Command: CommandNames.SwitchBoard, Value: BoardId board } && _controller.State.Session.Document.ActiveBoard.Id == board )
        {
            _showing.AdoptTrayBoard( );
        }
    }
}
