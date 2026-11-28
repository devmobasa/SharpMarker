using System.Collections.Concurrent;

namespace SharpMarker.Tooling;

/// <summary>
/// Starts owned child processes from one thread that lives as long as the tool. A child that asks to die with its parent, as
/// bubblewrap's <c>--die-with-parent</c> does through <c>PR_SET_PDEATHSIG</c>, is killed when the thread that forked it exits, not
/// the process. .NET retires idle thread-pool threads after about twenty seconds, so a confined application started from one was
/// killed partway through a longer run.
/// </summary>
internal static class ProcessSpawner
{
    private static readonly BlockingCollection<Action> Work = new( );

    private static readonly Thread Thread = Start( );

    /// <summary>Runs <paramref name="start"/> on the spawner thread and returns its result, or rethrows its exception.</summary>
    public static T Run<T>( Func<T> start )
    {
        if ( Environment.CurrentManagedThreadId == Thread.ManagedThreadId )
        {
            return start( );
        }

        var result = new TaskCompletionSource<T>( TaskCreationOptions.RunContinuationsAsynchronously );
        Work.Add( ( ) =>
        {
            try
            {
                result.SetResult( start( ) );
            }
            catch ( Exception error )
            {
                result.SetException( error );
            }
        } );

        return result
            .Task.GetAwaiter( )
            .GetResult( );
    }

    private static Thread Start( )
    {
        var thread = new Thread( ( ) =>
        {
            foreach ( var work in Work.GetConsumingEnumerable( ) )
            {
                work( );
            }
        } )
        { IsBackground = true, Name = "owned process spawner" };

        thread.Start( );

        return thread;
    }
}
