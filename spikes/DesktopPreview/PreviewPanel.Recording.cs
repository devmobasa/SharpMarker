using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewPanel
{
    private async Task<PreviewCaptureTarget?> ChooseRecordingDisplayAsync( uint? remembered, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        var displays = _displayHost.Read( );
        var display = displays.FirstOrDefault( item => ( uint ) item.Id == remembered );
        if ( display is null )
        {
            if ( _busy || _quitting || _dialogs is not IPreviewRecordingPicker picker )
            {
                throw new InvalidOperationException( "The recording display chooser is unavailable while a file action is open." );
            }

            BeginBusy( );
            try
            {
                ShowControls( );
                SetDialogMode( true );
                display = await picker.ChooseRecordingDisplayAsync( this, displays, _screen, stop );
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

        stop.ThrowIfCancellationRequested( );
        if ( display is null )
        {
            return null;
        }

        var current = _displayHost
            .Read( )
            .FirstOrDefault( item => item.Id == display.Id );
        if ( current is null || !display.HasSameGeometry( current ) )
        {
            throw new IOException( "The recording display changed during selection." );
        }

        var width = checked(( int ) Math.Round( display.LogicalSize.Width * display.BackingScale ));
        var height = checked(( int ) Math.Round( display.LogicalSize.Height * display.BackingScale ));
        Hide( );

        return new( checked(( uint ) display.Id), width, height, Environment.ProcessId ) { IncludeApplication = true };
    }

    private async Task PrepareRecordingQuitAsync( )
    {
        var shutdown = _session.ShutdownRecordingAsync( );
        try
        {
            await shutdown.WaitAsync( TimeSpan.FromSeconds( RecordingShutdownPolicy.GraceSeconds ), _readinessTime );
        }
        catch ( TimeoutException )
        {
            Console.Error.WriteLine( "The recording writer did not finish before Quit; retained fragments will be offered on restart." );
        }
    }
}

file static class RecordingShutdownPolicy
{
    internal const int GraceSeconds = 5;
}
