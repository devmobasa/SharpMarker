
using SharpMarker.Config;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewPanel
{
    private async Task<PreviewCaptureTarget?> ChooseRecordingDisplayAsync( uint? remembered, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        var displays = _displayHost.Read( );
        var display = displays.FirstOrDefault( item => ( uint ) item.Id == remembered );
        if ( display is null )
        {
            if ( _gate.Busy || _gate.Quitting || _dialogs is not IPreviewRecordingPicker picker )
            {
                throw new InvalidOperationException( "The recording display chooser is unavailable while a file action is open." );
            }

            _gate.BeginBusy( );
            try
            {
                ShowControls( );
                SetDialogMode( true );
                display = await picker.ChooseRecordingDisplayAsync( this, displays, _screen, stop );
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

    internal static async Task<bool> SaveBeforePromptAsync( PreviewSession session, TimeProvider time )
    {
        if ( !await WaitForRecordingAsync( session, session.RecordingWork, time ) )
        {
            return false;
        }

        if ( session.Controller.State.Recording == RecordingPhase.Recording )
        {
            if ( !session.Controller.Availability( CommandNames.RecordScreen ).Available )
            {
                session.Suspend( );
            }

            session.Execute( CommandNames.RecordScreen );
        }

        return await WaitForRecordingAsync( session, session.RecordingWork, time );
    }

    internal static Task WaitForShutdownAsync( PreviewSession session, Task shutdown, TimeProvider time ) =>
        WaitForRecordingAsync( session, shutdown, time );

    /// <summary>Whether the recording writer finished in time; what it retained is offered on the next start when it did not.</summary>
    private static async Task<bool> WaitForRecordingAsync( PreviewSession session, Task work, TimeProvider time )
    {
        try
        {
            await work.WaitAsync( TimeSpan.FromSeconds( GraceSeconds ), time );

            return true;
        }
        catch ( TimeoutException error )
        {
            session.Links.Failures.Report( PreviewFailureNames.RecordingShutdown, error );

            return false;
        }
    }
}
