using System.Diagnostics;

namespace SharpMarker.Tooling;

public static class HarnessWait
{
    public static async Task Until( Func<bool> predicate, Process? child, string name, TimeSpan? timeout = null, CancellationToken cancellation = default )
    {
        var started = Stopwatch.GetTimestamp( );
        var limit = timeout ?? TimeSpan.FromSeconds( 12 );
        while ( true )
        {
            cancellation.ThrowIfCancellationRequested( );
            if ( child is not null && child.HasExited )
            {
                throw new IOException( name + " exited; inspect its retained trace." );
            }

            if ( predicate( ) )
            {
                return;
            }

            if ( Stopwatch.GetElapsedTime( started ) >= limit )
            {
                throw new TimeoutException( name + " did not become ready." );
            }

            await Task
                .Delay( 25, cancellation )
                .ConfigureAwait( false );
        }
    }
}
