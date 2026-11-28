using SharpMarker.Foundation;

namespace SharpMarker.App;

/// <summary>
/// Encodes the PNGs of raw freezes as owned background work, one at a time. An encode whose desktop retired before its turn is
/// skipped. Shutdown cancels the encodes still waiting and waits for the one running, as it waits for workers.
/// </summary>
internal sealed class FrozenPngs : IDisposable
{
    private readonly object _gate = new( );

    private readonly SemaphoreSlim _turn = new( 1, 1 );

    private readonly CancellationTokenSource _closing = new( );

    private readonly HashSet<Task> _jobs = [];

    /// <summary>Test observation after shutdown cancels queued work and reaches its wait for running jobs; must not block.</summary>
    internal Action? ShutdownWaiting { get; init; }

    /// <summary>Encodes still waiting or running.</summary>
    internal int Pending
    {
        get
        {
            lock ( _gate )
            {
                return _jobs.Count( job => !job.IsCompleted );
            }
        }
    }

    /// <summary>Queues a desktop's encode after the ones before it. A closed encoder leaves the PNG to the desktop's first reader.</summary>
    internal void Queue( FrozenDesktop desktop )
    {
        Task job;
        lock ( _gate )
        {
            if ( _closing.IsCancellationRequested )
            {
                return;
            }

            var closing = _closing.Token;
            job = Task.Run( async ( ) =>
            {
                try
                {
                    await _turn
                        .WaitAsync( closing )
                        .ConfigureAwait( false );
                }
                catch ( OperationCanceledException )
                {
                    return;
                }

                try
                {
                    // A release can win against cancellation of the semaphore waiter. Owning the turn alone does not admit shutdown work.
                    if ( !closing.IsCancellationRequested )
                    {
                        desktop.EncodeUnlessRetired( );
                    }
                }
                finally
                {
                    _turn.Release( );
                }
            }, CancellationToken.None );

            _jobs.Add( job );
        }

        _ = job.ContinueWith( done =>
        {
            lock ( _gate )
            {
                _jobs.Remove( done );
            }
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default );
    }

    /// <summary>Cancels the encodes still waiting and waits for the one running.</summary>
    internal void Finish( TimeSpan timeout )
    {
        Task[] jobs;
        lock ( _gate )
        {
            _closing.Cancel( );
            jobs = [.. _jobs];
        }

        var finished = Task.WhenAll( jobs );
        if ( !finished.IsCompleted )
        {
            ShutdownWaiting?.Invoke( );
        }

        ShutdownWait.For( finished, timeout );
    }

    public void Dispose( )
    {
        Task[] jobs;
        lock ( _gate )
        {
            _closing.Cancel( );
            jobs = [.. _jobs];
        }

        _ = Task
            .WhenAll( jobs )
            .ContinueWith( _ =>
            {
                _closing.Dispose( );
                _turn.Dispose( );
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default );
    }
}
