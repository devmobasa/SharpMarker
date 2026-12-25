namespace SharpMarker.Desktop;

/// <summary>Tracks whether the panel is quitting, busy with an action, or waiting for idle before quitting.</summary>
internal sealed class PanelGate
{
    private readonly Action _released;

    private bool _quitting;

    private bool _busy;

    private TaskCompletionSource? _idle;

    private Task? _quitRequest;

    internal PanelGate( Action released )
    {
        ArgumentNullException.ThrowIfNull( released );

        _released = released;
    }

    internal bool Quitting => _quitting;

    internal bool Busy => _busy;

    internal bool QuitPending => _quitRequest is { IsCompleted: false };

    internal Task? QuitRequest => _quitRequest;

    internal bool TryBeginDispose( )
    {
        if ( _quitting )
        {
            return false;
        }

        _quitting = true;

        return true;
    }

    internal Task RequestQuitAsync( Func<Task> action )
    {
        if ( _quitRequest is not { IsCompleted: false } )
        {
            _quitRequest = RunWhenIdleAsync( action );
        }

        return _quitRequest;
    }

    internal async Task RunWhenIdleAsync( Func<Task> action )
    {
        while ( _busy && !_quitting )
        {
            await _idle!.Task;
        }

        if ( !_quitting )
        {
            await action( );
        }
    }

    internal void BeginBusy( )
    {
        _busy = true;
        _idle = new( TaskCreationOptions.RunContinuationsAsynchronously );
    }

    internal void EndBusy( )
    {
        _busy = false;
        var idle = _idle;
        _idle = null;
        idle?.TrySetResult( );
        _released( );
    }
}
