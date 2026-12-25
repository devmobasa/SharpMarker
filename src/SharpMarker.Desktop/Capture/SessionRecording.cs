using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop;

internal sealed class SessionRecording
{
    private readonly PreviewSession _session;

    private readonly IPreviewScreenRecording? _recording;

    private Task _recordingStart = Task.CompletedTask;

    private long _recordingGeneration;

    internal SessionRecording( PreviewSession session, IPreviewScreenRecording? recording )
    {
        ArgumentNullException.ThrowIfNull( session );

        _session = session;
        _recording = recording;
    }

    internal IPreviewScreenRecording? Backend => _recording;

    internal Func<uint?, CancellationToken, Task<PreviewCaptureTarget?>>? RecordingDisplayRequested { get; set; }

    internal Task RecordingWork { get; private set; } = Task.CompletedTask;

    internal Task RecordingCleanup { get; private set; } = Task.CompletedTask;

    internal void ExecuteEffect( Effect effect )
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

    internal async Task OfferRecoveryAsync( )
    {
        _session.CheckOwner( );
        var controller = _session.Controller;
        var generation = _recordingGeneration;
        try
        {
            if ( _recording is { } recorder && await recorder.FindAsync( ) && IsRecordingOwner( controller, generation ) )
            {
                controller.RecordingFound( );
                _session.NotifyOperationChanged( );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( IsRecordingOwner( controller, generation ) )
            {
                _session.TellHostNotice( "Unfinished recordings could not be checked: " + error.Message );
            }
        }
    }

    internal Task ShutdownAsync( )
    {
        _session.CheckOwner( );
        _recordingGeneration++;
        RecordingCleanup = RetireRecordingAsync( RecordingCleanup, _recordingStart );

        return RecordingCleanup;
    }

    internal void RestoreRecovery( )
    {
        RecordingCleanup = RestoreRecordingRecoveryAsync( RecordingCleanup );
    }

    private Task StartRecordingAsync( StartScreenRecording request )
    {
        var controller = _session.Controller;
        var generation = _recordingGeneration;
        _session.SetCaptureRetryCommand( CommandNames.RecordScreen );
        if ( _recording is not { } recorder )
        {
            return _session.RunOperation( request, _ => Task.FromResult<OperationCompletion>( request.Fail( PreviewCaptureNotice.Unavailable ) ) );
        }

        return _session.RunAuthorizedCapture( request, async stop =>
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
                if ( !_session.IsOperationCurrent( controller, request.Operation, token ) )
                {
                    throw new OperationCanceledException( token );
                }

                _session.RestoreAcquisition( request.Operation );

                return target;
            }, ( ) => Dispatcher.UIThread.Post( ( ) =>
            {
                if ( IsRecordingOwner( controller, generation ) )
                {
                    _session.Apply( controller.RecordingEnded( request.Operation ) );
                }
            } ), stop );
            if ( _session.IsOperationCurrent( controller, request.Operation, stop ) )
            {
                _session.SetCapturePermissionDenied( result.Failure?.Feedback is PreviewCaptureNotice { Reason: PreviewCaptureFailure.PermissionDenied } );
                _session.TellHostNotice( result.Describe( controller.UiText ) );
            }

            return result;
        }, authorize: recorder.AuthorizeExplicit );
    }

    private Task FinishRecordingAsync( FinishScreenRecording request )
    {
        var controller = _session.Controller;
        var generation = _recordingGeneration;
        var capture = controller.State.Config.Capture;

        return _session.RunOperation( request, async stop =>
        {
            if ( _recording is not { } recorder )
            {
                return request.Fail( PreviewCaptureNotice.Unavailable );
            }

            try
            {
                return await recorder.FinishAsync( request.Recover, capture, stop );
            }
            finally
            {
                if ( IsRecordingOwner( controller, generation ) )
                {
                    await OfferRecoveryAsync( );
                }
            }
        } );
    }

    private async Task AbandonRecordingAsync( )
    {
        var controller = _session.Controller;
        var generation = _recordingGeneration;
        try
        {
            await _recordingStart;
            if ( _recording is { } recorder )
            {
                await recorder.AbandonAsync( );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            _session.Links.Failures.Report( PreviewFailureNames.RecordingAbandon, error );
        }
        finally
        {
            if ( IsRecordingOwner( controller, generation ) )
            {
                controller.RecordingAbandoned( );
                _session.NotifyOperationChanged( );
            }
        }
    }

    private async Task DiscardRecordingAsync( )
    {
        var controller = _session.Controller;
        var generation = _recordingGeneration;
        try
        {
            if ( _recording is { } recorder )
            {
                await recorder.DiscardAsync( );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( IsRecordingOwner( controller, generation ) )
            {
                _session.TellHostNotice( "The unfinished recording could not be discarded: " + error.Message );
                await OfferRecoveryAsync( );
            }
        }
    }

    private bool IsRecordingOwner( InteractionController controller, long generation ) => !_session.IsDisposed &&
        generation == _recordingGeneration && ReferenceEquals( controller, _session.Controller );

    private async Task RetireRecordingAsync( Task previous, Task starting )
    {
        try
        {
            await previous;
            await starting;
            if ( _recording is { } recorder )
            {
                await recorder.ShutdownAsync( );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            _session.Links.Failures.Report( PreviewFailureNames.RecordingShutdown, error );
        }

        if ( !_session.IsDisposed && !_session.IsReplacing )
        {
            await OfferRecoveryAsync( );
        }
    }

    private async Task RestoreRecordingRecoveryAsync( Task cleanup )
    {
        await cleanup;
        if ( !_session.IsDisposed )
        {
            await OfferRecoveryAsync( );
        }
    }
}
