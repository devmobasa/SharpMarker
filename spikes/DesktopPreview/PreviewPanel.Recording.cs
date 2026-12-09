
using SharpMarker.Config;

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

        var target = PreviewCaptureTarget.ForRecording( display, SuppressCaptureControls );
        Hide( );

        return target;
    }
}

internal static class RecordingShutdownPolicy
{
    private const int GraceSeconds = 5;

    internal static async Task SaveBeforePromptAsync( PreviewSession session )
    {
        await session.RecordingWork;

        if ( session.Controller.State.Recording == RecordingPhase.Recording )
        {
            if ( !session.Controller.Availability( CommandNames.RecordScreen ).Available )
            {
                session.Suspend( );
            }

            session.Execute( CommandNames.RecordScreen );
        }

        await session.RecordingWork;
    }

    internal static async Task WaitForShutdownAsync( Task shutdown, TimeProvider time )
    {
        try
        {
            await shutdown.WaitAsync( TimeSpan.FromSeconds( GraceSeconds ), time );
        }
        catch ( TimeoutException )
        {
            Console.Error.WriteLine( "The recording writer did not finish before Quit; retained fragments will be offered on restart." );
        }
    }
}
