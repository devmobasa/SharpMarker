using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Recording;

/// <summary>
/// The take's lifecycle as one immutable phase, swapped atomically. Start, stop, shutdown and abandon run on the owner, workers and the
/// closing thread, and the leftover scans run on workers; each reads the phase once, so none sees a take half started or half ended.
/// </summary>
public sealed partial class ScreenRecording
{
    private TakePhase _phase = TakePhase.Idle.Instance;

    private abstract record TakePhase
    {
        internal sealed record Idle : TakePhase
        {
            internal static readonly Idle Instance = new( );
        }

        /// <summary>The take has a folder but no recorder yet; it is no leftover either.</summary>
        internal sealed record Starting( RecordingTake Take ) : TakePhase;

        internal sealed record Running( RecordingTake Take, Task<ProcessResult> Recorder, CancellationTokenSource Kill ) : TakePhase;

        /// <summary>Stop, shutdown or abandon has claimed the recorder and is ending it; anyone else waits for <see cref="Ended"/>.</summary>
        internal sealed record Ending( Running From, Task Ended ) : TakePhase;
    }

    /// <summary>One party's hold on the recorder: the phase it moved to, and what tells the others it is done.</summary>
    private sealed record Claim( TakePhase.Ending Phase, TaskCompletionSource Done );

    private bool TryMove( TakePhase from, TakePhase to ) => ReferenceEquals( Interlocked.CompareExchange( ref _phase, to, from ), from );

    /// <summary>
    /// Takes the running recorder for the caller, which alone ends it and disposes its kill switch. While another party is ending it, this
    /// waits for that and looks again; with no recorder running there is nothing to claim.
    /// </summary>
    private async Task<Claim?> ClaimAsync( )
    {
        while ( true )
        {
            var phase = Volatile.Read( ref _phase );
            if ( phase is TakePhase.Ending ending )
            {
                await ending.Ended.ConfigureAwait( false );

                continue;
            }

            if ( phase is not TakePhase.Running running )
            {
                return null;
            }

            var done = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
            var claimed = new TakePhase.Ending( running, done.Task );
            if ( TryMove( running, claimed ) )
            {
                return new( claimed, done );
            }
        }
    }

    /// <summary>Ends a claim: <paramref name="next"/> is Idle once the recorder has ended, or the running phase again when it has not.</summary>
    private void Finish( Claim claim, TakePhase next )
    {
        TryMove( claim.Phase, next );
        claim.Done.TrySetResult( );
    }

    /// <summary>The take a phase holds, which a leftover scan must leave alone.</summary>
    private static RecordingTake? TakeOf( TakePhase phase ) => phase switch
    {
        TakePhase.Starting starting => starting.Take,
        TakePhase.Running running => running.Take,
        TakePhase.Ending ending => ending.From.Take,
        _ => null
    };

    /// <summary>
    /// Takes out of the phase that a save or a discard is working on. A take once went back to Idle before ffmpeg copied it, so a recovery
    /// refresh during a slow copy offered it, and discarding it deleted the files being saved.
    /// </summary>
    private ImmutableList<RecordingTake> _held = [];

    /// <summary>Holds a take for the caller alone; false when a save or a discard already holds it.</summary>
    private bool TryHold( RecordingTake take ) => ImmutableInterlocked.Update( ref _held, held => IsHeld( held, take ) ? held : held.Add( take ) );

    private void Release( RecordingTake take ) => ImmutableInterlocked.Update( ref _held, held => held.RemoveAll( take.IsSameAs ) );

    private static bool IsHeld( ImmutableList<RecordingTake> held, RecordingTake take ) => held.Exists( take.IsSameAs );

    /// <summary>Saves a take the caller holds, and lets it go once it is published, kept to be offered again, or given up on.</summary>
    private async Task<RecordingSaved> SaveHeldAsync( RecordingTake take, CaptureConfig capture, CancellationToken stop )
    {
        try
        {
            return await SaveAsync( take, capture, stop )
                .ConfigureAwait( false );
        }
        finally
        {
            Release( take );
        }
    }
}
