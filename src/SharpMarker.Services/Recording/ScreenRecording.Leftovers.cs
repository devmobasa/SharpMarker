using System.Collections.Immutable;
using System.Runtime.ExceptionServices;
using SharpMarker.Config;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Services.Recording;

/// <summary>The takes earlier runs left: finding them, asking their recorders to finish, and saving them.</summary>
public sealed partial class ScreenRecording
{
    /// <summary>Takes that never reached the screenshot folder, as after a crash. A recorder that outlived the app is asked to finish first.</summary>
    public async Task<ImmutableArray<RecordingTake>> FindUnfinishedAsync( CancellationToken stop )
    {
        var takes = await StoppedLeftoversAsync( stop )
            .ConfigureAwait( false );

        return [.. takes.Where( take => take.HasVideo )];
    }

    /// <summary>A read-only refresh; a currently owned recorder is excluded without contacting any recorder socket.</summary>
    public SharpMarker.Interaction.Runtime.Core.RecordingFacts? InspectUnfinished( ) => RecordingTake.Summarize( LeftBehind( ) );

    /// <summary>
    /// What earlier runs left, each told to finish. A recorder that is there but does not answer may still be writing, so its take is left alone.
    /// </summary>
    private async Task<ImmutableArray<RecordingTake>> StoppedLeftoversAsync( CancellationToken stop )
    {
        var stopped = ImmutableArray.CreateBuilder<RecordingTake>( );
        foreach ( var take in LeftBehind( ) )
        {
            var reply = File.Exists( take.Socket ) ? await AskToStopAsync( take, _leftoverDeadline, stop ).ConfigureAwait( false ) : StopReply.Gone;
            if ( reply != StopReply.Silent )
            {
                stopped.Add( take );
            }
        }

        // A take that a save or a discard took hold of while the recorders were asked is no longer left behind.
        var held = Volatile.Read( ref _held );

        return [.. stopped.Where( take => !IsHeld( held, take ) )];
    }

    /// <summary>
    /// Saves every leftover take. One that cannot be saved stays and does not keep the takes after it from being saved; the first such
    /// failure is thrown once all were tried.
    /// </summary>
    public async Task<RecordingSaved> RecoverAsync( CaptureConfig capture, CancellationToken stop )
    {
        var takes = await FindUnfinishedAsync( stop )
            .ConfigureAwait( false );

        RecordingSaved saved = new( null, new FixedWorkerNotice( WorkerNoticeId.RecordingFinishedEmpty ) );
        ExceptionDispatchInfo? failure = null;
        foreach ( var take in takes )
        {
            if ( !TryHold( take ) )
            {
                continue;
            }

            try
            {
                saved = await SaveHeldAsync( take, capture, stop )
                    .ConfigureAwait( false );
            }
            catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
            {
                failure ??= ExceptionDispatchInfo.Capture( error );
            }
        }

        failure?.Throw( );

        return saved;
    }

    /// <summary>
    /// What earlier runs left: never the take starting, running or ending, which lies in the same folder, nor one being saved or deleted. The
    /// folders are listed before the phase is read: a start marks its take as under way before it makes the folder, so a take whose folder
    /// was listed is in the phase. The phase is read before the held takes: a stop holds its take before the phase lets it go.
    /// </summary>
    private ImmutableArray<RecordingTake> LeftBehind( )
    {
        var found = _find( root );
        var current = TakeOf( Volatile.Read( ref _phase ) );
        var held = Volatile.Read( ref _held );

        return [.. found.Where( take => !take.IsSameAs( current ) && !IsHeld( held, take ) )];
    }
}
