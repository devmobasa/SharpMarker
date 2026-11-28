using System.Diagnostics;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

/// <summary>Gives a measurement worker time to release input before stopping its private bus and detached helpers.</summary>
public static class OwnerWorker
{
    public static async Task Run( string executable, IEnumerable<string> arguments, string root, IReadOnlyDictionary<string, string> environment,
        CancellationToken cancellation, TimeSpan? cleanupBudget = null, TimeSpan? eofGrace = null )
    {
        var wait = cleanupBudget ?? TimeSpan.FromSeconds( 45 );
        var grace = eofGrace ?? TimeSpan.FromSeconds( 1 );
        if ( wait <= TimeSpan.Zero || grace < TimeSpan.Zero )
        {
            throw new ArgumentException( "Worker cleanup needs a positive budget and a nonnegative EOF grace." );
        }

        cancellation.ThrowIfCancellationRequested( );
        using var directory = new TemporaryDirectory( LocalNames.SmOwnerWorker );
        var sessions = new OwnedSessions( Path.Combine( directory.Root, LocalNames.SessionsJsonl ), Guid
            .NewGuid( )
            .ToString( ConfigTokens.GuidFormats.Compact ) );

        using var child = sessions.Start( executable, arguments, root, environment );
        using var signal = ProcessSignal.Open( child.Id );
        using var drains = new CancellationTokenSource( );
        var readers = Task.WhenAll( Forward( child.StandardOutput, Console.Out, drains.Token ), Forward( child.StandardError, Console.Error, drains.Token ) );
        try
        {
            await child
                .WaitForExitAsync( cancellation )
                .ConfigureAwait( false );

            if ( child.ExitCode != 0 )
            {
                throw new IOException( $"Owner-check worker failed with exit code {child.ExitCode}." );
            }
        }
        finally
        {
            try
            {
                if ( !child.HasExited )
                {
                    ProcessSignal.Terminate( signal );
                    await Stop( child, sessions, wait, grace )
                        .ConfigureAwait( false );
                }
            }
            finally
            {
                sessions.Kill( );
                drains.Cancel( );
                await FinishReaders( readers )
                    .ConfigureAwait( false );
            }
        }
    }

    private static async Task Stop( Process child, OwnedSessions sessions, TimeSpan budget, TimeSpan grace )
    {
        try
        {
            await child
                .WaitForExitAsync( )
                .WaitAsync( budget )
                .ConfigureAwait( false );
        }
        catch ( TimeoutException )
        {
            sessions.KillOwnedGroup( child.Id );
            await child
                .WaitForExitAsync( )
                .WaitAsync( TimeSpan.FromSeconds( 5 ) )
                .ConfigureAwait( false );

            // The input helper owns its own session. The worker's closed pipe must reach it before its bus is stopped.
            await Task
                .Delay( grace )
                .ConfigureAwait( false );
        }
    }

    private static async Task Forward( StreamReader input, TextWriter output, CancellationToken cancellation )
    {
        var buffer = new char[4096];
        while ( await input
                    .ReadAsync( buffer, cancellation )
                    .ConfigureAwait( false ) is var count &&
                count > 0 )
        {
            await output
                .WriteAsync( buffer.AsMemory( 0, count ), cancellation )
                .ConfigureAwait( false );
        }
    }

    private static async Task FinishReaders( Task readers )
    {
        try
        {
            await readers
                .WaitAsync( TimeSpan.FromSeconds( 2 ) )
                .ConfigureAwait( false );
        }
        catch ( Exception error ) when ( error is OperationCanceledException or IOException or TimeoutException )
        {
            // Closing the private pipes during cleanup is expected; it must not replace the worker's failure.
        }
    }
}

file static class LocalNames
{
    internal const string SessionsJsonl = "sessions.jsonl";

    internal const string SmOwnerWorker = "sm-owner-worker-";
}
