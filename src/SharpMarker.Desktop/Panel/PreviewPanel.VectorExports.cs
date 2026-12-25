namespace SharpMarker.Desktop;

internal sealed partial class PreviewPanel
{
    private async Task<string?> ChooseVectorFileAsync( PreviewVectorDestination destination, CancellationToken stop )
    {
        if ( _gate.Busy || _gate.Quitting )
        {
            throw new InvalidOperationException( "Finish the current file action first." );
        }

        _gate.BeginBusy( );
        try
        {
            ShowControls( );
            SetDialogMode( true );
            var configured = _session.Controller.State.Config.Capture.ScreenshotDirectory;
            var directory = PreviewExportService.ResolveDirectory( configured, PreviewExportService.UserHome( ) );
            var suggested = Path.Combine( directory, destination.SuggestedName );
            var path = await _dialogs.SaveFileAsync( this, destination.Title, destination.Extension, suggested );
            stop.ThrowIfCancellationRequested( );

            return path;
        }
        finally
        {
            if ( !_gate.Quitting )
            {
                SetDialogMode( false );
            }

            _gate.EndBusy( );
        }
    }
}
