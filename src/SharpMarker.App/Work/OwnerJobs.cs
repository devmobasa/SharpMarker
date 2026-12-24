using Microsoft.Extensions.Logging;
using SharpMarker.Foundation;

namespace SharpMarker.App;

/// <summary>Kinds of background work owned by <see cref="OwnerJobs"/>, named for shutdown logs and tests.</summary>
internal enum OwnerJob
{
    AbandonRecording,
    ReadRecentScreenshots,
    UseRecentScreenshot,
    UpdateCheck,
    DebugInfo,
    Appearance,
    Notification,
    ShowNotice,
    WindowList,
    OnboardingLoad,
    ReleaseNotice
}

/// <summary>
/// Registry for background work that is not an operation. Each job posts its own result and must never wait for the owner thread, because
/// <see cref="Finish"/> blocks that thread while it waits for running jobs.
/// </summary>
internal sealed class OwnerJobs( ILogger logger ) : IDisposable
{
    private readonly object _gate = new( );

    private readonly CancellationTokenSource _stop = new( );

    private readonly List<(OwnerJob Job, Task Work)> _running = [];

    private bool _disposed;

    private bool _abandoned;

    /// <summary>The names of jobs that are still running.</summary>
    internal IReadOnlyList<OwnerJob> Unfinished
    {
        get
        {
            lock ( _gate )
            {
                _running.RemoveAll( static entry => entry.Work.IsCompleted );

                return [.. _running.Select( static entry => entry.Job )];
            }
        }
    }

    /// <summary>
    /// Starts <paramref name="work"/> on the thread pool with the registry's cancellation token. It does not pass the token to
    /// <see cref="Task.Run(Func{Task})"/>, so a started job always runs. May be called from any thread. Does nothing after disposal.
    /// </summary>
    internal Task Start( OwnerJob job, Func<CancellationToken, Task> work )
    {
        ArgumentNullException.ThrowIfNull( work );

        CancellationToken token;
        Task task;
        lock ( _gate )
        {
            if ( _disposed )
            {
                return Task.CompletedTask;
            }

            _running.RemoveAll( static entry => entry.Work.IsCompleted );
            token = _stop.Token;
            task = Task.Run( ( ) => RunAsync( job, work, token ) );
            _running.Add( (job, task) );
        }

        return task;
    }

    /// <summary>
    /// Tracks work that has already started, using the same failure and cancellation rules as <see cref="Start"/>. May be called from any
    /// thread and is also accepted after <see cref="Finish"/> so a later call waits for it. Does nothing after disposal.
    /// </summary>
    internal Task Track( OwnerJob job, Task work )
    {
        ArgumentNullException.ThrowIfNull( work );

        lock ( _gate )
        {
            if ( _disposed )
            {
                return Task.CompletedTask;
            }

            _running.RemoveAll( static entry => entry.Work.IsCompleted );
            var token = _stop.Token;
            var tracked = ObserveAsync( job, work, token );
            _running.Add( (job, tracked) );

            return tracked;
        }
    }

    /// <summary>Cancels the registry's token without waiting for running jobs.</summary>
    internal void Cancel( )
    {
        lock ( _gate )
        {
            if ( !_disposed )
            {
                _stop.Cancel( );
            }
        }
    }

    /// <summary>
    /// Cancels the token and waits for all running jobs together up to <paramref name="timeout"/>. When time runs out, logs the names of
    /// unfinished jobs, forgets them so no later call waits for them again, and throws <see cref="TimeoutException"/>. May be called more
    /// than once; jobs started later receive a cancelled token and are waited for by the next call.
    /// </summary>
    internal void Finish( TimeSpan timeout )
    {
        (OwnerJob Job, Task Work)[] pending;
        lock ( _gate )
        {
            if ( _disposed )
            {
                return;
            }

            _stop.Cancel( );
            _running.RemoveAll( static entry => entry.Work.IsCompleted );
            pending = [.. _running];
        }

        if ( pending.Length == 0 )
        {
            return;
        }

        try
        {
            var all = Task.WhenAll( pending.Select( static entry => entry.Work ) );
            ShutdownWait.For( all, timeout );
        }
        catch ( TimeoutException )
        {
            ForgetTimedOut( pending );

            throw;
        }

        lock ( _gate )
        {
            _running.RemoveAll( static entry => entry.Work.IsCompleted );
        }
    }

    public void Dispose( )
    {
        Task[] pending;
        bool disposeStop;
        lock ( _gate )
        {
            if ( _disposed )
            {
                return;
            }

            _disposed = true;
            _stop.Cancel( );
            pending = [.. _running.Select( static entry => entry.Work )];
            _running.Clear( );
            disposeStop = !_abandoned;
        }

        if ( !disposeStop )
        {
            return;
        }

        if ( pending.Length == 0 )
        {
            _stop.Dispose( );

            return;
        }

        _ = Task.WhenAll( pending )
            .ContinueWith( _ => _stop.Dispose( ), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default );
    }

    private async Task RunAsync( OwnerJob job, Func<CancellationToken, Task> work, CancellationToken token )
    {
        try
        {
            await work( token )
                .ConfigureAwait( false );
        }
        catch ( OperationCanceledException ) when ( token.IsCancellationRequested )
        {
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            logger.LogWarning( error, "Background job {Job} failed.", job );
        }
    }

    private async Task ObserveAsync( OwnerJob job, Task work, CancellationToken token )
    {
        try
        {
            await work.ConfigureAwait( false );
        }
        catch ( OperationCanceledException ) when ( token.IsCancellationRequested )
        {
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            logger.LogWarning( error, "Background job {Job} failed.", job );
        }
    }

    private void ForgetTimedOut( (OwnerJob Job, Task Work)[] pending )
    {
        var unfinished = pending
            .Where( static entry => !entry.Work.IsCompleted )
            .Select( static entry => entry.Job )
            .ToArray( );

        var tasks = pending
            .Select( static entry => entry.Work )
            .ToHashSet( );

        lock ( _gate )
        {
            if ( unfinished.Length > 0 )
            {
                _abandoned = true;
            }

            _running.RemoveAll( entry => tasks.Contains( entry.Work ) || entry.Work.IsCompleted );
        }

        if ( unfinished.Length > 0 )
        {
            logger.LogWarning( "Background jobs did not finish in time: {Jobs}.", unfinished );
        }
    }
}
