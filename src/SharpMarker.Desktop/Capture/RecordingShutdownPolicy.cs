using SharpMarker.Config;

namespace SharpMarker.Desktop;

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
