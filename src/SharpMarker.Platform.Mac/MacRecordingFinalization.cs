using System.Runtime.ExceptionServices;
using SharpMarker.Foundation;

namespace SharpMarker.Platform.Mac;

internal static class MacRecordingFinalization
{
    internal static void CancelEmptyTake( bool hasFrames, Action cancel )
    {
        if ( !hasFrames )
        {
            cancel( );
        }
    }

    /// <summary>
    /// Before a stop finishes the writer, the stream's start and its static-frame pulse must be done. ScreenCaptureKit may never run the
    /// start's completion handler, so the start is waited for only <paramref name="limit"/>; the stop has already cancelled the pulse.
    /// </summary>
    internal static async Task WaitBeforeStopAsync( Task start, Task pulse, TimeSpan limit )
    {
        try
        {
            await start
                .WaitAsync( limit )
                .ConfigureAwait( false );
        }
        catch ( TimeoutException )
        {
            Console.Error.WriteLine( "The recording stream did not report its start; stopping without it." );
        }

        await pulse
            .ConfigureAwait( false );
    }

    internal static async Task FinishAsync( Action repeat, Func<Task> finishWriter, Func<Action, Task> onQueue )
    {
        ExceptionDispatchInfo? timingFailure = null;
        try
        {
            await onQueue( repeat )
                .ConfigureAwait( false );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            timingFailure = ExceptionDispatchInfo.Capture( error );
        }

        try
        {
            Task finish = Task.CompletedTask;
            await onQueue( ( ) => finish = finishWriter( ) )
                .ConfigureAwait( false );

            await finish
                .ConfigureAwait( false );
        }
        finally
        {
            // Finalize even when the last timestamp fails, then surface that original stop failure to the owner.
            timingFailure?.Throw( );
        }
    }

    /// <summary>A start that has not answered by then is taken as lost; the same 5 s the Mac host's Quit gives a recording to stop.</summary>
    internal const int StartWaitSeconds = 5;
}
