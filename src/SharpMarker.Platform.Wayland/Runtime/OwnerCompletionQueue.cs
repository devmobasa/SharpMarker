using System.Collections.Concurrent;
using SharpMarker.Foundation;

namespace SharpMarker.Platform.Wayland;

/// <summary>Worker-to-owner ownership transfer; close disposes late payloads, and drain attempts every completion.</summary>
public sealed class OwnerCompletionQueue<T>( Action<T> dispose ) : IDisposable
{
    private readonly ConcurrentQueue<T> _queue = new( );

    private readonly object _gate = new( );

    private readonly int _fd = PosixInterop.CreateEventFd( );

    private bool _closed;

    internal int FileDescriptor => _fd;

    public bool Post( T result )
    {
        lock ( _gate )
        {
            if ( _closed )
            {
                dispose( result );

                return false;
            }

            _queue.Enqueue( result );
            PosixInterop.SignalEventFd( _fd );

            return true;
        }
    }

    public bool Wait( TimeSpan? timeout = null )
    {
        var milliseconds = timeout is { } value ? ( int ) Math.Clamp( Math.Ceiling( value.TotalMilliseconds ), 0, int.MaxValue ) : -1;
        var ready = PosixInterop.Poll( -1, _fd, false, milliseconds );
        if ( ready.WakeReadable )
        {
            Acknowledge( );
        }

        return ready.WakeReadable;
    }

    public void Drain( Action<T> handle ) => DrainCore( handle, disposing: false );

    private void DrainCore( Action<T> handle, bool disposing )
    {
        List<Exception>? errors = null;
        while ( _queue.TryDequeue( out var result ) )
        {
            try
            {
                handle( result );
            }
            catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
            {
                (errors ??= []).Add( error );
                if ( !disposing )
                {
                    try
                    {
                        dispose( result );
                    }
                    catch ( Exception releaseError ) when ( !FailureCause.IsOutOfMemory( releaseError ) )
                    {
                        errors.Add( releaseError );
                    }
                }
            }
        }

        if ( errors is not null )
        {
            throw new AggregateException( errors );
        }
    }

    internal void Acknowledge( ) => PosixInterop.DrainEventFd( _fd );

    public void Dispose( )
    {
        lock ( _gate )
        {
            if ( _closed )
            {
                return;
            }

            _closed = true;
            try
            {
                DrainCore( dispose, disposing: true );
            }
            finally
            {
                PosixInterop.Close( _fd );
            }
        }
    }
}
