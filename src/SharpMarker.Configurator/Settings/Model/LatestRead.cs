using SharpMarker.Foundation;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// A reading where only the newest request counts, delivered on the thread that asked, the UI thread. Each request cancels the reading
/// before it and lets it finish, whatever its outcome, before reading again, so one reading runs at a time. A reading that a newer request
/// or <see cref="Dispose"/> cancelled delivers nothing, and so does one that fails, without keeping the next from reading.
/// </summary>
internal sealed class LatestRead<T>( Func<CancellationToken, Task<T>> read, Action<T> deliver ) : IDisposable
{
    private readonly CancellationTokenSource _stop = new( );

    private CancellationTokenSource? _current;

    private Task _reading = Task.CompletedTask;

    /// <summary>Asks for a reading; the one in flight is cancelled and finishes first.</summary>
    internal void Request( )
    {
        _current?.Cancel( );
        _current?.Dispose( );
        _current = CancellationTokenSource.CreateLinkedTokenSource( _stop.Token );
        _reading = ReadAsync( _reading, _current.Token );
    }

    /// <summary>Cancels the reading in flight; nothing is delivered afterwards.</summary>
    public void Dispose( )
    {
        _stop.Cancel( );
        _current?.Dispose( );
        _stop.Dispose( );
    }

    private async Task ReadAsync( Task previous, CancellationToken stop )
    {
        // The reading before has been cancelled; waiting for it without taking its outcome keeps one reading at a time, and a reading that
        // failed cannot fail the ones after it.
        await Task.WhenAny( previous );
        if ( stop.IsCancellationRequested )
        {
            return;
        }

        T value;
        try
        {
            value = await read( stop );
        }
        catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
        {
            return;
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            // A reading is a best-effort view of something outside Settings: one that fails leaves the last delivered one in place.
            return;
        }

        if ( !stop.IsCancellationRequested )
        {
            deliver( value );
        }
    }
}
