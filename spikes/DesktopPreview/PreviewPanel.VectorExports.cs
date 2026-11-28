namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewPanel
{
    private async Task<string?> ChooseVectorFileAsync( PreviewVectorDestination destination, CancellationToken stop )
    {
        if ( _busy || _quitting )
        {
            throw new InvalidOperationException( "Finish the current file action first." );
        }

        BeginBusy( );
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
            if ( !_quitting )
            {
                SetDialogMode( false );
            }

            EndBusy( );
        }
    }
}
