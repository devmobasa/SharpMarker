using System.Collections.Concurrent;

namespace SharpMarker.Hosting.Tests;

internal sealed class CompletionQueue<T>( Action<T> dispose ) : IDisposable
{
    private readonly ConcurrentQueue<T> _queue = new( );

    private readonly object _gate = new( );

    private readonly AutoResetEvent _arrived = new( false );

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
            _arrived.Set( );

            return true;
        }
    }

    internal bool Wait( TimeSpan timeout ) => _arrived.WaitOne( timeout );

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
            _arrived.Dispose( );
        }
    }
}
