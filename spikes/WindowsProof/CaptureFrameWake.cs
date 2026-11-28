namespace SharpMarker.WindowsProof;

/// <summary>
/// Wakes the capture loop when a frame arrives, the target closes or the capture stops, instead of polling. A signal sent before the loop
/// waits ends its next wait at once. A WinRT callback already dispatched can still run after unsubscription, so a signal after
/// <see cref="Close"/> is dropped rather than touching a disposed handle.
/// </summary>
internal sealed class CaptureFrameWake : IDisposable
{
    private readonly AutoResetEvent _wake = new( false );

    private readonly WaitHandle[] _waits;

    private readonly Lock _gate = new( );

    private bool _listening = true;

    internal CaptureFrameWake( CancellationToken stop ) => _waits = [_wake, stop.WaitHandle];

    internal void Signal( )
    {
        lock ( _gate )
        {
            if ( _listening )
            {
                _wake.Set( );
            }
        }
    }

    /// <summary>Waits for a signal, the stop or the timeout, whichever comes first; a timeout already spent returns at once.</summary>
    internal void Wait( TimeSpan timeout )
    {
        if ( timeout > TimeSpan.Zero )
        {
            WaitHandle.WaitAny( _waits, ( int ) Math.Ceiling( timeout.TotalMilliseconds ) );
        }
    }

    internal void Close( )
    {
        lock ( _gate )
        {
            _listening = false;
        }
    }

    public void Dispose( )
    {
        Close( );
        _wake.Dispose( );
    }
}
