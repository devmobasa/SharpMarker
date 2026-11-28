namespace SharpMarker.Foundation;

/// <summary>Final shutdown deadlines do not depend on scheduling a ThreadPool timeout continuation.</summary>
public static class ShutdownWait
{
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
            work
                .GetAwaiter( )
                .GetResult( );
        }
    }
}
