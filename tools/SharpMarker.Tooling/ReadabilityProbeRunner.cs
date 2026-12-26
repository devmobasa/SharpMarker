using System.Runtime.ExceptionServices;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

internal sealed record ReadabilityProbeJob( int Priority, int OutputIndex, Func<OwnedSessions, CancellationToken, Task<string?>> Execute );

internal static class ReadabilityProbeRunner
{
    internal static int DefaultWorkerCount( int processorCount, int maxConcurrency ) => Math.Clamp( processorCount - 1, 1, maxConcurrency );

    internal static IReadOnlyList<ReadabilityProbeJob> SelectShard( IReadOnlyList<ReadabilityProbeJob> jobs, ReadabilityShard? shard )
    {
        var ordered = jobs
            .OrderBy( job => job.Priority )
            .ThenBy( job => job.OutputIndex )
            .ToArray( );

        if ( shard is not { } selected )
        {
            return ordered;
        }

        var targetRemainder = selected.Index - 1;
        var subset = new List<ReadabilityProbeJob>( );
        for ( var position = 0; position < ordered.Length; position++ )
        {
            if ( position % selected.Total == targetRemainder )
            {
                subset.Add( ordered[position] );
            }
        }

        return subset;
    }

    internal static async Task<string?[]> Run( IReadOnlyList<ReadabilityProbeJob> jobs, int maxConcurrency, CancellationToken cancellation )
    {
        if ( jobs.Count == 0 )
        {
            return [];
        }

        var workerCount = Math.Min( jobs.Count, DefaultWorkerCount( Environment.ProcessorCount, maxConcurrency ) );

        // Each worker uses its own OwnedSessions to keep its registry file and MSBuild node group isolated, so concurrent builds
        // never write one registry or kill another worker's running build on timeout. Roslyn's VBCSCompiler server is user-scoped
        // and shared across workers to keep metadata caches warm, so every session stays alive until KillSessions runs in finally
        // after all workers complete.
        using var registry = new TemporaryDirectory( LocalNames.SmStyleServers );
        var sessions = CreateSessions( registry.Root, workerCount );
        try
        {
            return await RunJobs( jobs, sessions, cancellation )
                .ConfigureAwait( false );
        }
        finally
        {
            KillSessions( sessions );
        }
    }

    private sealed class FailureState( CancellationTokenSource run )
    {
        private ExceptionDispatchInfo? _first;

        internal void Record( Exception error )
        {
            Interlocked.CompareExchange( ref _first, ExceptionDispatchInfo.Capture( error ), null );
            run.Cancel( );
        }

        internal void ThrowIfRecorded( ) => _first?.Throw( );
    }

    private static OwnedSessions[] CreateSessions( string registryRoot, int count )
    {
        var sessions = new OwnedSessions[count];
        for ( var index = 0; index < count; index++ )
        {
            var registryPath = Path.Combine( registryRoot, $"processes-{index}.jsonl" );
            var token = Guid
                .NewGuid( )
                .ToString( ConfigTokens.GuidFormats.Compact );

            sessions[index] = new OwnedSessions( registryPath, token );
        }

        return sessions;
    }

    private static void KillSessions( OwnedSessions[] sessions )
    {
        List<Exception>? errors = null;
        foreach ( var session in sessions )
        {
            try
            {
                session.Kill( );
            }
            catch ( Exception error )
            {
                errors ??= [];
                errors.Add( error );
            }
        }

        if ( errors is { Count: > 0 } )
        {
            throw new AggregateException( "Failed to stop one or more readability validation sessions.", errors );
        }
    }

    private static async Task<string?[]> RunJobs( IReadOnlyList<ReadabilityProbeJob> jobs, OwnedSessions[] sessions, CancellationToken cancellation )
    {
        var outputCount = jobs.Max( job => job.OutputIndex ) + 1;
        var lines = new string?[outputCount];
        var scheduled = jobs
            .OrderBy( job => job.Priority )
            .ThenBy( job => job.OutputIndex )
            .ToArray( );

        var nextIndex = -1;
        using var run = CancellationTokenSource.CreateLinkedTokenSource( cancellation );
        var failures = new FailureState( run );
        var workers = new Task[sessions.Length];
        for ( var slot = 0; slot < sessions.Length; slot++ )
        {
            var session = sessions[slot];
            workers[slot] = RunWorker( scheduled, lines, session, ( ) => Interlocked.Increment( ref nextIndex ), run, failures, cancellation );
        }

        await Task
            .WhenAll( workers )
            .ConfigureAwait( false );

        failures.ThrowIfRecorded( );
        cancellation.ThrowIfCancellationRequested( );

        return lines;
    }

    private static async Task RunWorker( ReadabilityProbeJob[] jobs, string?[] lines, OwnedSessions session, Func<int> takeNext,
        CancellationTokenSource run, FailureState failures, CancellationToken callerCancellation )
    {
        while ( !run.IsCancellationRequested )
        {
            var index = takeNext( );
            if ( index >= jobs.Length )
            {
                return;
            }

            try
            {
                var job = jobs[index];
                lines[job.OutputIndex] = await job
                    .Execute( session, run.Token )
                    .ConfigureAwait( false );
            }
            catch ( OperationCanceledException ) when ( !callerCancellation.IsCancellationRequested && run.IsCancellationRequested )
            {
                return;
            }
            catch ( Exception error )
            {
                failures.Record( error );

                return;
            }
        }
    }
}

file static class LocalNames
{
    internal const string SmStyleServers = "sm-style-servers-";
}
