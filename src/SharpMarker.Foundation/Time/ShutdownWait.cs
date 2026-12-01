using System.Runtime.ExceptionServices;

namespace SharpMarker.Foundation;

/// <summary>Final shutdown deadlines do not depend on scheduling a ThreadPool timeout continuation.</summary>
public static class ShutdownWait
{
    /// <summary>
    /// Waits for <paramref name="work"/> until <paramref name="remaining"/> runs out. A failure is thrown as itself. When the work joined
    /// several tasks and more than one failed, they are thrown together, so the shutdown log shows each of them and not only the first.
    /// </summary>
    public static void For( Task? work, TimeSpan remaining )
    {
        if ( work is null )
        {
            return;
        }

        try
        {
            if ( !work.Wait( remaining ) )
            {
                throw new TimeoutException( "The shutdown wait budget expired." );
            }
        }
        catch ( AggregateException )
        {
            if ( work.Exception is { InnerExceptions.Count: > 1 } failures )
            {
                ExceptionDispatchInfo.Throw( failures );
            }

            work
                .GetAwaiter( )
                .GetResult( );
        }
    }
}
