using System.Collections.Concurrent;

namespace SharpMarker.Hosting.Tests;

internal sealed class CompletionQueue<T>( Action<T> dispose ) : IDisposable
{
    private readonly ConcurrentQueue<T> _queue = new( );

    private readonly object _gate = new( );

    private bool _closed;

    internal bool Post( T result )
    {
        lock ( _gate )
        {
            if ( _closed )
            {
                dispose( result );

                return false;
            }

            _queue.Enqueue( result );

            return true;
        }
    }

    internal void Drain( Action<T> handle )
    {
        while ( _queue.TryDequeue( out var result ) )
        {
            handle( result );
        }
    }

    public void Dispose( )
    {
        lock ( _gate )
        {
            if ( _closed )
            {
                return;
            }

            _closed = true;
            Drain( dispose );
        }
    }
}
