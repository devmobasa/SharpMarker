using global::Wayland;

namespace SharpMarker.Platform.Wayland;

/// <summary>
/// A surface's frame pacing and its one outstanding frame callback. With frame callbacks on, a render waits for the callback of the frame
/// before it; a commit that needs a callback outside the pacing, for a capture, a restore or a pick, asks for one too. Abandoning forgets
/// both, so a callback that may never come holds nothing back.
/// </summary>
internal sealed class FrameRequestCoalescer( bool useFrameCallbacks )
{
    private bool _awaitingFrameCallback;

    private bool _pendingRender;

    private long _nextCallbackToken;

    private long _activeCallbackToken;

    /// <summary>The callback the last commit that asked for one waits for, paced or not.</summary>
    private WlCallback? _callback;

    /// <summary>Whether <see cref="_callback"/> belongs to a capture's transparent frame.</summary>
    private bool _callbackHides;

    /// <summary>A frame callback is still to come: the pacing waits for one, or a commit asked for one outside the pacing.</summary>
    internal bool IsAwaitingFrameCallback => _awaitingFrameCallback || _callback is not null;

    /// <summary>A commit's frame callback is outstanding, whether or not the pacing waits for it.</summary>
    internal bool HasCallback => _callback is not null;

    public bool HasPendingRender => _pendingRender;

    public bool TryScheduleRender( )
    {
        if ( !useFrameCallbacks || !_awaitingFrameCallback )
        {
            return true;
        }

        _pendingRender = true;

        return false;
    }

    public long MarkFrameSubmitted( )
    {
        if ( !useFrameCallbacks )
        {
            _pendingRender = false;

            return 0;
        }

        _awaitingFrameCallback = true;
        _pendingRender = false;
        _activeCallbackToken = ++_nextCallbackToken;

        return _activeCallbackToken;
    }

    /// <summary>Commits a frame; a commit that throws abandons it, and <paramref name="abandoned"/> settles whatever waited for it.</summary>
    public void Submit( Action<long> submit, Action? abandoned )
    {
        var token = MarkFrameSubmitted( );
        try
        {
            submit( token );
        }
        catch
        {
            Abandon( );
            abandoned?.Invoke( );

            throw;
        }
    }

    /// <summary>The commit asked for <paramref name="callback"/>; <paramref name="hides"/> when its frame is a capture's transparent one.</summary>
    internal void Track( WlCallback callback, bool hides )
    {
        _callback = callback;
        _callbackHides = hides;
    }

    /// <summary>A frame callback came: its proxy goes, and the outstanding one is forgotten when it is this one.</summary>
    internal void Release( WlCallback callback )
    {
        callback.DestroyProxy( );
        if ( _callback == callback )
        {
            _callback = null;
            _callbackHides = false;
        }
    }

    public void DeferRender( )
    {
        _pendingRender = true;
    }

    /// <summary>Forgets a capture's transparent frame's callback, which must not hold back the frame that restores; any other one stays.</summary>
    internal void AbandonHiding( )
    {
        if ( _callbackHides )
        {
            Abandon( );
        }
    }

    /// <summary>
    /// Forgets a frame callback that may never arrive, because the surface was unmapped, and any render waiting for
    /// it. The outstanding callback's proxy goes, and a callback for the forgotten frame is ignored as stale.
    /// </summary>
    public void Abandon( )
    {
        _callback?.DestroyProxy( );
        _callback = null;
        _callbackHides = false;
        _awaitingFrameCallback = false;
        _pendingRender = false;
        _activeCallbackToken = 0;
    }

    public FrameCallbackCompletion CompleteFrameCallback( long callbackToken )
    {
        if ( !useFrameCallbacks )
        {
            return new FrameCallbackCompletion( false, false );
        }

        if ( callbackToken == 0 || callbackToken != _activeCallbackToken )
        {
            return new FrameCallbackCompletion( false, false );
        }

        _awaitingFrameCallback = false;
        _activeCallbackToken = 0;
        var hadPendingRender = _pendingRender;
        _pendingRender = false;

        return new FrameCallbackCompletion( true, hadPendingRender );
    }
}

internal readonly record struct FrameCallbackCompletion( bool Accepted, bool HadPendingRender );
