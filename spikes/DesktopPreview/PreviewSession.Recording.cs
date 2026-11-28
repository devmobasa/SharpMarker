using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewSession
{
    internal PreviewScreenRecording? ScreenRecording { get; init; }

    internal Func<uint?, CancellationToken, Task<MacCaptureTarget?>>? RecordingDisplayRequested { get; set; }

    internal Task RecordingWork { get; private set; } = Task.CompletedTask;

    internal Task RecordingCleanup { get; private set; } = Task.CompletedTask;

    private Task _recordingStart = Task.CompletedTask;

    private long _recordingGeneration;

    private void ExecuteRecordingEffect( Effect effect )
    {
        switch ( effect )
        {
            case StartScreenRecording start:
                _recordingStart = StartRecordingAsync( start );
                RecordingWork = _recordingStart;

                break;
            case FinishScreenRecording finish:
                RecordingWork = FinishRecordingAsync( finish );

                break;
            case AbandonScreenRecording:
                RecordingWork = AbandonRecordingAsync( );

                break;
            case DiscardScreenRecording:
                RecordingWork = DiscardRecordingAsync( );

                break;
        }
    }

    private Task StartRecordingAsync( StartScreenRecording request )
    {
        var controller = Controller;
        var generation = _recordingGeneration;
        _captureRetryCommand = CommandNames.RecordScreen;
        var recorder = ScreenRecording;
        if ( recorder is null )
        {
            return RunOperation( request, _ => Task.FromResult<OperationCompletion>( request.Fail( new MacCaptureNotice( MacCaptureFailure.Unavailable ) ) ) );
        }

        return RunAuthorizedCapture( request, async stop =>
        {
            await RecordingCleanup;
            stop.ThrowIfCancellationRequested( );
            var result = await recorder.StartAsync( request.RememberScreen, async ( remembered, token ) =>
            {
                if ( RecordingDisplayRequested is not { } choose )
                {
                    throw new IOException( "The recording display chooser is unavailable." );
                }

                var target = await choose( remembered, token );
                token.ThrowIfCancellationRequested( );
                if ( !IsOperationCurrent( controller, request.Operation, token ) )
                {
                    throw new OperationCanceledException( token );
                }

                return target;
            }, ( ) => Dispatcher.UIThread.Post( ( ) =>
            {
                if ( IsRecordingOwner( controller, generation ) )
                {
                    Apply( controller.RecordingEnded( request.Operation ) );
                }
            } ), stop );
            if ( IsOperationCurrent( controller, request.Operation, stop ) )
            {
                CapturePermissionDenied = result.Failure?.Feedback is MacCaptureNotice { Reason: MacCaptureFailure.PermissionDenied };
                TellHostNotice( result.Describe( controller.UiText ) );
            }

            return result;
        }, authorize: recorder.AuthorizeExplicit );
    }

    private Task FinishRecordingAsync( FinishScreenRecording request )
    {
        var controller = Controller;
        var generation = _recordingGeneration;
        var capture = controller.State.Config.Capture;

        return RunOperation( request, async stop =>
        {
            if ( ScreenRecording is not { } recorder )
            {
                return request.Fail( new MacCaptureNotice( MacCaptureFailure.Unavailable ) );
            }

            try
            {
                return await recorder.FinishAsync( request.Recover, capture, stop );
            }
            finally
            {
                if ( IsRecordingOwner( controller, generation ) )
                {
                    await OfferRecordingRecoveryAsync( );
                }
            }
        } );
    }

    private async Task AbandonRecordingAsync( )
    {
        var controller = Controller;
        var generation = _recordingGeneration;
        try
        {
            await _recordingStart;
            if ( ScreenRecording is { } recorder )
            {
                await recorder.AbandonAsync( );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            Console.Error.WriteLine( "Recording abandonment failed: " + error.Message );
        }
        finally
        {
            if ( IsRecordingOwner( controller, generation ) )
            {
                controller.RecordingAbandoned( );
                NotifyOperationChanged( );
            }
        }
    }

    private async Task DiscardRecordingAsync( )
    {
        var controller = Controller;
        var generation = _recordingGeneration;
        try
        {
            if ( ScreenRecording is { } recorder )
            {
                await recorder.DiscardAsync( );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( IsRecordingOwner( controller, generation ) )
            {
                TellHostNotice( "The unfinished recording could not be discarded: " + error.Message );
                await OfferRecordingRecoveryAsync( );
            }
        }
    }

    internal async Task OfferRecordingRecoveryAsync( )
    {
        CheckOwner( );
        var controller = Controller;
        var generation = _recordingGeneration;
        try
        {
            if ( ScreenRecording is { } recorder && await recorder.FindAsync( ) && IsRecordingOwner( controller, generation ) )
            {
                controller.RecordingFound( );
                NotifyOperationChanged( );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( IsRecordingOwner( controller, generation ) )
            {
                TellHostNotice( "Unfinished recordings could not be checked: " + error.Message );
            }
        }
    }

    private bool IsRecordingOwner( InteractionController controller, long generation ) => !_disposed &&
        generation == _recordingGeneration && ReferenceEquals( controller, Controller );

    internal Task ShutdownRecordingAsync( )
    {
        CheckOwner( );
        _recordingGeneration++;
        RecordingCleanup = RetireRecordingAsync( RecordingCleanup, _recordingStart );

        return RecordingCleanup;
    }

    private async Task RetireRecordingAsync( Task previous, Task starting )
    {
        try
        {
            await previous;
            await starting;
            if ( ScreenRecording is { } recorder )
            {
                await recorder.ShutdownAsync( );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            Console.Error.WriteLine( "Recording shutdown failed; retained fragments may be recovered: " + error.Message );
        }

        if ( !_disposed && !_replacing )
        {
            await OfferRecordingRecoveryAsync( );
        }
    }

    private async Task RestoreRecordingRecoveryAsync( Task cleanup )
    {
        await cleanup;
        if ( !_disposed )
        {
            await OfferRecordingRecoveryAsync( );
        }
    }
}
