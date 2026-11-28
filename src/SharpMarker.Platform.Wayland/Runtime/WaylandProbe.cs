using System.Diagnostics;
using global::Wayland;

namespace SharpMarker.Platform.Wayland;

/// <summary>A registry sync on its owning thread, with a bounded poll and paired prepare/read or cancel on every exit.</summary>
internal sealed class WaylandProbe : WlCallback.IEvents
{
    private const int CancellationPollMilliseconds = 25;

    private bool _done;

    public void OnDone( uint callbackData ) => _done = true;

    internal static void Wait( WaylandDisplay display, TimeSpan timeout, CancellationToken stop )
    {
        var callback = display.Sync( );
        var probe = new WaylandProbe( );
        callback.Events = probe;

        try
        {
            probe.DispatchUntilDone( display, timeout, stop );
        }
        finally
        {
            callback.DestroyProxy( );
        }
    }

    private void DispatchUntilDone( WaylandDisplay display, TimeSpan timeout, CancellationToken stop )
    {
        var started = Stopwatch.GetTimestamp( );
        while ( !_done )
        {
            stop.ThrowIfCancellationRequested( );
            var remaining = timeout - Stopwatch.GetElapsedTime( started );
            if ( remaining <= TimeSpan.Zero )
            {
                throw new TimeoutException( );
            }

            DispatchPending( display );
            if ( _done )
            {
                return;
            }

            if ( display.PrepareRead( ) != 0 )
            {
                continue;
            }

            var milliseconds = ( int ) Math.Min( CancellationPollMilliseconds, Math.Ceiling( remaining.TotalMilliseconds ) );
            ReadOrCancel( display, milliseconds );
        }
    }

    /// <summary>Dispatches the queued events and returns how many there were.</summary>
    internal static int DispatchPending( WaylandDisplay display )
    {
        var dispatched = display.DispatchPending( );
        if ( dispatched < 0 )
        {
            throw new IOException( "Wayland dispatch failed." );
        }

        return dispatched;
    }

    internal static bool ReadOrCancel( WaylandDisplay display, int milliseconds, int wakeDescriptor = -1 )
    {
        var prepared = true;
        try
        {
            var flushed = display.TryFlush( );
            if ( flushed is { Succeeded: false, WouldBlock: false } )
            {
                throw new IOException( "Wayland flush failed." );
            }

            var ready = PosixInterop.Poll( display.GetFileDescriptor( ), wakeDescriptor, flushed.WouldBlock, milliseconds );
            if ( ready.WaylandFailed || ready.WakeFailed )
            {
                throw new IOException( "Wayland connection closed." );
            }

            if ( ready.WaylandReadable )
            {
                prepared = false;
                if ( display.ReadEvents( ) < 0 )
                {
                    throw new IOException( "Wayland read failed." );
                }
            }

            return ready.WakeReadable;
        }
        finally
        {
            if ( prepared )
            {
                display.CancelRead( );
            }
        }
    }
}
