namespace SharpMarker.Tooling;

/// <summary>A failed cleanup step after a failed run; the message keeps both failures.</summary>
public sealed class HarnessCleanupException( Exception original, IReadOnlyList<Exception> cleanup ) : AggregateException(
    original.Message + " Cleanup also failed: " + string.Join( " ", cleanup.Select( error => error.Message ) ), [original, .. cleanup] )
{
    public Exception Original { get; } = original;
}

/// <summary>Runs every cleanup step even when an earlier one fails, and never hides the run's own failure.</summary>
public static class HarnessCleanup
{
    /// <summary>
    /// Without an original failure, a single cleanup failure is thrown as is. With one, the caller's exception is replaced by
    /// a <see cref="HarnessCleanupException"/> that reports both, so a failed cursor restore is never lost and never retried.
    /// </summary>
    public static async Task Finish( Exception? original, params Func<Task>[] steps )
    {
        var failures = new List<Exception>( );
        foreach ( var step in steps )
        {
            try
            {
                await step( )
                    .ConfigureAwait( false );
            }
            catch ( Exception error ) when ( error is not OutOfMemoryException )
            {
                failures.Add( error );
            }
        }

        if ( failures.Count == 0 )
        {
            return;
        }

        if ( original is not null )
        {
            throw new HarnessCleanupException( original, failures );
        }

        if ( failures.Count == 1 )
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw( failures[0] );
        }

        throw new AggregateException( "Harness cleanup failed: " + string.Join( " ", failures.Select( error => error.Message ) ), failures );
    }
}
