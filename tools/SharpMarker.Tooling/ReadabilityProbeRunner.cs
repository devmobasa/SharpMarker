using System.Runtime.ExceptionServices;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

internal sealed record ReadabilityProbeJob(
    int Priority,
    int OutputIndex,
    string Name,
    string CommandSummary,
    Func<OwnedSessions, CancellationToken, Task<string>> Execute );

internal static class ReadabilityProbeRunner
{
    internal const string FailurePrefix = "Readability negative control '";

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

        if ( subset.Count == 0 )
        {
            throw new ArgumentException(
                $"Shard {selected} selected 0 of {ordered.Length} readability negative controls.",
                nameof( shard ) );
        }

        return subset;
    }

    internal static Task Run( IReadOnlyList<ReadabilityProbeJob> jobs, int maxConcurrency, TextWriter output, CancellationToken cancellation )
    {
        if ( jobs.Count == 0 )
        {
            return Task.CompletedTask;
        }

        var workerCount = Math.Min( jobs.Count, DefaultWorkerCount( Environment.ProcessorCount, maxConcurrency ) );

        return RunWithWorkerCount( jobs, workerCount, output, cancellation );
    }

    internal static async Task RunWithWorkerCount( IReadOnlyList<ReadabilityProbeJob> jobs, int workerCount, TextWriter output,
        CancellationToken cancellation )
    {
        if ( jobs.Count == 0 )
        {
            return;
        }

        // All workers share one ownership token so one cleanup sweep stops any MSBuild or VBCSCompiler process group started by any worker,
        // while per-worker registry files prevent concurrent writes from colliding.
        using var registry = new TemporaryDirectory( LocalNames.SmStyleServers );
        var sessions = CreateSessions( registry.Root, workerCount );
        Exception? primaryFailure = null;
        try
        {
            await RunJobs( jobs, sessions, output, cancellation )
                .ConfigureAwait( false );
        }
        catch ( Exception error )
        {
            primaryFailure = error;

            throw;
        }
        finally
        {
            KillSessions( sessions, suppressErrors: primaryFailure is not null );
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

    internal static OwnedSessions[] CreateSessions( string registryRoot, int count )
    {
        var token = Guid
            .NewGuid( )
            .ToString( ConfigTokens.GuidFormats.Compact );

        var sessions = new OwnedSessions[count];
        for ( var index = 0; index < count; index++ )
        {
            var registryPath = Path.Combine( registryRoot, $"processes-{index}.jsonl" );
            sessions[index] = new OwnedSessions( registryPath, token );
        }

        return sessions;
    }

    private static void KillSessions( OwnedSessions[] sessions, bool suppressErrors )
    {
        if ( sessions.Length == 0 )
        {
            return;
        }

        try
        {
            // Every worker session shares one run token, so a single sweep stops all MSBuild and VBCSCompiler process groups from this run.
            sessions[0].Kill( );
        }
        catch when ( suppressErrors )
        {
            // Keep the primary readability failure rather than replacing it with a cleanup error.
        }
    }

    private static async Task RunJobs( IReadOnlyList<ReadabilityProbeJob> jobs, OwnedSessions[] sessions, TextWriter output, CancellationToken cancellation )
    {
        var scheduled = jobs
            .OrderBy( job => job.Priority )
            .ThenBy( job => job.OutputIndex )
            .ToArray( );

        var nextIndex = -1;
        var outputLock = new Lock( );
        using var run = CancellationTokenSource.CreateLinkedTokenSource( cancellation );
        var failures = new FailureState( run );
        var workers = new Task[sessions.Length];
        for ( var slot = 0; slot < sessions.Length; slot++ )
        {
            var session = sessions[slot];
            workers[slot] = RunWorker( scheduled, session, output, outputLock, ( ) => Interlocked.Increment( ref nextIndex ), run, failures, cancellation );
        }

        await Task
            .WhenAll( workers )
            .ConfigureAwait( false );

        failures.ThrowIfRecorded( );
        cancellation.ThrowIfCancellationRequested( );
    }

    private static async Task RunWorker( ReadabilityProbeJob[] jobs, OwnedSessions session, TextWriter output, Lock outputLock, Func<int> takeNext,
        CancellationTokenSource run, FailureState failures, CancellationToken callerCancellation )
    {
        while ( !run.IsCancellationRequested )
        {
            var index = takeNext( );
            if ( index >= jobs.Length )
            {
                return;
            }

            var job = jobs[index];
            try
            {
                var line = await job
                    .Execute( session, run.Token )
                    .ConfigureAwait( false );

                WriteOutputLine( output, outputLock, line );
            }
            catch ( OperationCanceledException ) when ( !callerCancellation.IsCancellationRequested && run.IsCancellationRequested )
            {
                return;
            }
            catch ( OperationCanceledException ) when ( callerCancellation.IsCancellationRequested )
            {
                return;
            }
            catch ( Exception error )
            {
                failures.Record( WithJobContext( job, error ) );

                return;
            }
        }
    }

    private static void WriteOutputLine( TextWriter output, Lock outputLock, string line )
    {
        if ( string.IsNullOrEmpty( line ) )
        {
            return;
        }

        lock ( outputLock )
        {
            output.WriteLine( line );
            output.Flush( );
        }
    }

    private static Exception WithJobContext( ReadabilityProbeJob job, Exception error )
    {
        if ( error is InvalidDataException && error.Message.StartsWith( FailurePrefix, StringComparison.Ordinal ) )
        {
            return error;
        }

        if ( HasJobContext( error.Message, job ) )
        {
            return error;
        }

        var message = $"{FailurePrefix}{job.Name}' failed ({job.CommandSummary}): {error.Message}";
        if ( error is TimeoutException )
        {
            return new TimeoutException( message, error );
        }

        if ( error is InvalidDataException )
        {
            return new InvalidDataException( message, error );
        }

        return new InvalidOperationException( message, error );
    }

    private static bool HasJobContext( string message, ReadabilityProbeJob job ) =>
        message.Contains( job.Name, StringComparison.Ordinal ) &&
        message.Contains( job.CommandSummary, StringComparison.Ordinal );
}

file static class LocalNames
{
    internal const string SmStyleServers = "sm-style-servers-";
}
