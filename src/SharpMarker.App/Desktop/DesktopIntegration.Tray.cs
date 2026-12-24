using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Tray;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.App;

internal sealed partial class DesktopIntegration
{
    private void StartRecentScreenshots( )
    {
        RecentCaptures.Recorded += CaptureRecorded;
        RefreshRecentScreenshots( );
    }

    private void CaptureRecorded( RecentCapture _ ) => RefreshRecentScreenshots( );

    private void RefreshRecentScreenshots( ) => Jobs.Start( OwnerJob.ReadRecentScreenshots, _ =>
    {
        ReadRecentScreenshots( );

        return Task.CompletedTask;
    } );

    private void ReadRecentScreenshots( )
    {
        // Keep each worker's history read and publication in order.
        lock ( _trayMenu )
        {
            _post( new RecentScreenshotsChanged( RecentCaptures.Read( ) ) );
        }
    }

    private void UseRecentScreenshot( string command, string path )
    {
        var text = _controller.UiText.Capture;
        var reveal = command == TrayActionNames.RevealScreenshot;
        var receipt = _receipts.Receiving;
        var clipboard = _host.Clipboard;

        Jobs.Start( OwnerJob.UseRecentScreenshot, async stop =>
        {
            if ( reveal )
            {
                var found = RecentCaptures.ReadExisting( path ) is not null;
                _post( new RecentScreenshotChecked( path, receipt, found ) );

                return;
            }

            try
            {
                var bytes = RecentCaptures.ReadImage( path );
                var result = await clipboard
                    .WriteAsync( bytes, Path.GetExtension( path ), stop )
                    .ConfigureAwait( false );

                if ( result.Success || stop.IsCancellationRequested )
                {
                    return;
                }
            }
            catch ( FileNotFoundException )
            {
                _post( new RecentScreenshotChecked( path, receipt, Found: false ) );

                return;
            }
            catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
            {
            }

            if ( stop.IsCancellationRequested )
            {
                return;
            }

            await Notifications
                .SendAsync( text.RecentScreenshots, text.RecentScreenshotCopyFailed )
                .ConfigureAwait( false );
        } );
    }

    private void CompleteRecentScreenshotCheck( RecentScreenshotChecked result )
    {
        if ( _host.Stopped )
        {
            return;
        }

        if ( !result.Found )
        {
            var text = _controller.UiText.Capture;
            _trayMenu.RecentScreenshots = _trayMenu.RecentScreenshots.RemoveAll( capture => capture.Path == result.Path );
            RefreshRecentScreenshots( );
            _receipts.RefuseReceipt( result.Receipt, text.RecentScreenshotMissing );
            Notifications.Send( text.RecentScreenshots, text.RecentScreenshotMissing );
        }
        else if ( TrayMenuModel.Ready( _controller ) )
        {
            _host.Effects( new OpenFolder( result.Path, FileVerified: true ) );
        }
        else
        {
            RefuseTray( TrayActionNames.RevealScreenshot, result.Receipt );
        }
    }

    private StatusNotifierTray? _tray;

    private readonly TrayMenuModel _trayMenu = new( );

    internal void StartTray( )
    {
        if ( _daemonMode && _host.Config.Daemon.Tray && !_launch.NoTray )
        {
            _tray = new( Environment.GetEnvironmentVariable( ConfigTokens.EnvironmentNames.DBUSSESSIONBUSADDRESS ), TrayMenu( ),
                action => _post( new TrayRequested( action ) ), _logger, menuOpened: RefreshRecentScreenshots );
            StartRecentScreenshots( );
        }
    }

    private void PublishTray( ) => _tray?.Publish( TrayMenu( ) );

    private TraySnapshot TrayMenu( ) =>
        _trayMenu.Capture( _controller, _host.Overlay is not null, _host.LanguageText.Tray, AvailableRelease, _trayMenu.RecentScreenshots );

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

        if ( action.Command == TrayActionNames.AnswerQuestion )
        {
            if ( !_showing.AnswerQuestion( ) )
            {
                _receipts.RefuseReceipt( ReceivedCommandRefusal.Hidden );
            }

            return;
        }

        if ( !TrayMenuModel.Ready( _controller ) )
        {
            RefuseTray( action.Command, _receipts.Receiving );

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
        else if ( action is { Command: TrayActionNames.CopyScreenshot or TrayActionNames.RevealScreenshot, Value: string path } )
        {
            UseRecentScreenshot( action.Command, path );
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
    private void RefuseTray( string command, ulong receipt )
    {
        var busy = _controller.UiText.AppNotices.TrayBusy;
        _receipts.RefuseReceipt( receipt, busy );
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
