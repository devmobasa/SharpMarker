using SharpMarker.Config;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Recording;

namespace SharpMarker.App;

internal sealed partial class CaptureCoordinator
{
    /// <summary>Made with the application, before the startup worker looks for leftovers, so every thread reaches the one recorder.</summary>
    private readonly RecordingConditions _recordingConditions = new( setup.Recorder, context.Controller, context.Completions, context.Logger );

    /// <summary>The latest start, which a give-up must wait for, as it may be about to take the recorder.</summary>
    private Task _recordingStart = Task.CompletedTask;

    internal void RefreshRecordingCondition( ) => _recordingConditions.Refresh( );

    internal void StartRecordingDiscovery( Task startup ) => _recordingConditions.StartDiscovery( startup );

    /// <summary>Starts a recording. The overlay steps aside for the desktop's screen chooser and comes back with the first frame.</summary>
    private void StartRecording( StartScreenRecording request )
    {
        _recordingConditions.Invalidate( );
        BeginAcquisition( request.Operation, stop =>
        {
            var work = BeginRecording( request, stop );
            Volatile.Write( ref _recordingStart, work );

            return work;
        }, null, interactive: false );
    }

    private async Task<OperationCompletion<RecordingBegun>> BeginRecording( StartScreenRecording request, CancellationToken stop )
    {
        var acquisition = Acquisition( request.Operation );

        var failure = await _recordingConditions.Recorder
            .StartAsync( request.RememberScreen, ( ) => _completions.Post( new RecordingStopped( request.Operation ) ), stop, acquisition )
            .ConfigureAwait( false );

        if ( failure is not null )
        {
            return new OperationFailure( failure );
        }

        try
        {
            await acquisition.PixelsAcquired( stop )
                .ConfigureAwait( false );
        }
        catch ( OperationCanceledException )
        {
            await _recordingConditions.Recorder
                .AbandonAsync( )
                .ConfigureAwait( false );

            throw;
        }

        return new RecordingBegun( );
    }

    private void FinishRecording( FinishScreenRecording request )
    {
        _recordingConditions.Invalidate( );
        var capture = _host.Config.Capture;
        _workers.Start( request, async stop =>
        {
            RecordingSaved saved;
            try
            {
                var recorder = _recordingConditions.Recorder;
                var work = request.Recover ? recorder.RecoverAsync( capture, stop ) : recorder.StopAsync( capture, stop );
                saved = await work.ConfigureAwait( false );
            }
            catch ( Exception )
            {
                _recordingConditions.OfferKept( );

                throw;
            }

            if ( saved.Path is not { } path )
            {
                _recordingConditions.OfferKept( );

                return new OperationFailure( saved.Notice );
            }

            _recordingConditions.OfferKept( );

            return new OperationMessage( saved.Notice, false, path );
        } );
    }

    private void HandleRecording( RecordingSignal signal )
    {
        _recordingConditions.Accept( signal );
        switch ( signal )
        {
            case RecordingStopped stopped:
                _host.Run( _controller.RecordingEnded( stopped.Start ) );

                break;
            case RecordingAbandoned:
                _controller.RecordingAbandoned( );

                break;
        }
    }

    /// <summary>Ends a start given up on, once it can no longer take the recorder. Task.WhenAny waits for it however it ended.</summary>
    private async Task AbandonRecordingAsync( )
    {
        try
        {
            await Task
                .WhenAny( Volatile.Read( ref _recordingStart ) )
                .ConfigureAwait( false );

            await _recordingConditions.Recorder
                .AbandonAsync( )
                .ConfigureAwait( false );
        }
        finally
        {
            _completions.Post( new RecordingAbandoned( ) );
        }
    }

}
