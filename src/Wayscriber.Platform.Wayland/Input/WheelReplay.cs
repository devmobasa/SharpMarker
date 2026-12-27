using global::Wayland;
using Microsoft.Extensions.Logging;
using Wayscriber.Domain;

namespace Wayscriber.Platform.Wayland;

/// <summary>
/// Replays plain wheel frames to the window under a transparent overlay in a single socket write, surrounded by <c>wl_display.sync</c>
/// callbacks that suppress echoed pointer and keyboard events and disable replay after repeated non-grabbed misses.
/// </summary>
internal sealed class WheelReplay : IDisposable
{
    /// <summary>Consecutive non-grabbed replays that keep pointer focus on the overlay before replay turns off for this session.</summary>
    internal const int StrikesToDisable = 3;

    private readonly ILogger _logger;

    private readonly HashSet<uint> _heldButtons = [];

    private readonly Queue<WlCallback> _pendingStarts = [];

    private readonly Queue<WlCallback> _pendingEnds = [];

    private readonly SyncEvents _startEvents;

    private readonly SyncEvents _endEvents;

    private PointerInjector? _injector;

    private RawWheelFrame _pending;

    private bool _inBatch;

    private bool _grabbed;

    private bool _left;

    private int _strikes;

    private bool _pointerLeftDuringBatch;

    private bool _keyboardLeftDuringBatch;

    private bool _disposed;

    internal WheelReplay( PointerInjector? injector, ILogger logger )
    {
        _injector = injector;
        _logger = logger;
        _startEvents = new( this, isStart: true );
        _endEvents = new( this, isStart: false );
    }

    internal Action? DeferredPointerLeave { get; set; }

    internal Action? DeferredKeyboardLeave { get; set; }

    internal bool Available => _injector is not null;

    internal bool InBatch => _inBatch;

    internal bool NoButtonHeld => _heldButtons.Count == 0;

    internal bool HasPending => _pending.HasAny;

    internal void RecordValue( uint time, WlPointer.AxisEnum axis, double value )
    {
        if ( _injector is not null )
        {
            _pending.RecordValue( time, axis, value );
        }
    }

    internal void RecordDiscrete( WlPointer.AxisEnum axis, int discrete )
    {
        if ( _injector is not null )
        {
            _pending.RecordDiscrete( axis, discrete );
        }
    }

    internal void RecordValue120( WlPointer.AxisEnum axis, int value120 )
    {
        if ( _injector is not null )
        {
            _pending.RecordValue120( axis, value120 );
        }
    }

    internal void RecordSource( WlPointer.AxisSourceEnum source )
    {
        if ( _injector is not null )
        {
            _pending.Source = source;
        }
    }

    internal void RecordStop( uint time, WlPointer.AxisEnum axis )
    {
        if ( _injector is not null )
        {
            _pending.RecordStop( time, axis );
        }
    }

    internal bool TryHandleAxisSource( WlPointer.AxisSourceEnum source, bool canAcceptAxis )
    {
        if ( _inBatch )
        {
            return true;
        }

        if ( canAcceptAxis )
        {
            RecordSource( source );
        }

        return false;
    }

    internal bool TryHandleAxisStop( uint time, WlPointer.AxisEnum axis, bool canAcceptAxis )
    {
        if ( _inBatch )
        {
            return true;
        }

        if ( !Available )
        {
            return false;
        }

        if ( canAcceptAxis )
        {
            RecordStop( time, axis );
        }

        return true;
    }

    internal RawWheelFrame TakePending( )
    {
        var raw = _pending;
        _pending = default;

        return raw;
    }

    /// <summary>Claims and, when idle, replays a pending wheel frame; returns true when the frame must not adjust overlay state.</summary>
    internal bool TryHandlePending( SeatInput owner, WlSurface? surface, Point2 position, bool canAcceptAxis, SeatScroll scroll )
    {
        if ( !_pending.HasAny )
        {
            return false;
        }

        var raw = TakePending( );
        if ( !Available || !canAcceptAxis || surface is null || !owner.ShouldTakePlainWheel( position, owner.Mods ) )
        {
            return false;
        }

        scroll.Clear( );
        if ( NoButtonHeld && owner.CanReplayWheelNow( ) && owner.Compositor is { } compositor && owner.Seat is { } seat )
        {
            TryReplay( owner.Display, compositor, seat, surface, position, in raw, owner.IsPassingThrough( surface ) );
        }

        return true;
    }

    internal void Button( uint button, bool pressed )
    {
        if ( pressed )
        {
            _heldButtons.Add( button );
        }
        else
        {
            // A release whose press went to another client is not ours to track.
            _heldButtons.Remove( button );
        }
    }

    /// <summary>Button state is undefined after <c>wl_pointer.leave</c>.</summary>
    internal void PointerLeft( )
    {
        _heldButtons.Clear( );
        _left = true;
    }

    internal void ResetPointer( )
    {
        _heldButtons.Clear( );
        _pending = default;
        _pointerLeftDuringBatch = false;
    }

    internal void ResetKeyboard( ) => _keyboardLeftDuringBatch = false;

    /// <summary>Defers a pointer leave observed during an active replay batch until <see cref="OnSyncEnd"/> reconciles it.</summary>
    internal bool TryDeferPointerLeave( )
    {
        if ( !_inBatch )
        {
            return false;
        }

        _pointerLeftDuringBatch = true;

        return true;
    }

    /// <summary>Consumes an echoed pointer enter matching the deferred leave on the same surface.</summary>
    internal bool TryTakeEchoPointerEnter( bool sameSurface )
    {
        if ( !_inBatch || !_pointerLeftDuringBatch )
        {
            return false;
        }

        _pointerLeftDuringBatch = false;

        return sameSurface;
    }

    /// <summary>Defers a keyboard leave observed during an active replay batch (for example Sway <c>focus_follows_mouse</c>).</summary>
    internal bool TryDeferKeyboardLeave( )
    {
        if ( !_inBatch )
        {
            return false;
        }

        _keyboardLeftDuringBatch = true;

        return true;
    }

    /// <summary>Consumes an echoed keyboard enter matching a deferred leave during an active replay batch.</summary>
    internal bool TryTakeEchoKeyboardEnter( )
    {
        if ( !_inBatch || !_keyboardLeftDuringBatch )
        {
            return false;
        }

        _keyboardLeftDuringBatch = false;

        return true;
    }

    /// <summary>
    /// Empties the surface input region, re-picks focus with a 1-pixel step, replays <paramref name="frame"/>, and restores the input
    /// region and cursor position in one flushed write.
    /// </summary>
    internal bool TryReplay( WaylandDisplay display, WlCompositor compositor, WlSeat seat, WlSurface surface, Point2 position,
        in RawWheelFrame frame, bool passesThroughNow )
    {
        if ( _injector is not { } injector || passesThroughNow )
        {
            return false;
        }

        // The batch must start on an empty buffer so a flush forced mid-batch cannot split it across reads.
        var flushed = display.TryFlush( );
        if ( !flushed.Succeeded )
        {
            _logger.LogWarning( "scroll_passthrough: wheel frame dropped, connection did not flush (errno {Errno}).", flushed.Error );

            return false;
        }

        var step = position.X >= 1f ? -1d : 1d;
        var empty = compositor.CreateRegion( );
        try
        {
            var start = display.Sync( );
            start.Events = _startEvents;
            _pendingStarts.Enqueue( start );

            injector.Motion( seat, frame.Time, step );
            surface.SetInputRegion( empty );
            surface.Commit( );
            injector.Motion( seat, frame.Time, -step );
            injector.Scroll( seat, frame.Time, in frame );
            surface.SetInputRegion( null );
            surface.Commit( );
            injector.Motion( seat, frame.Time, step );
            injector.Motion( seat, frame.Time, -step );

            var end = display.Sync( );
            end.Events = _endEvents;
            _pendingEnds.Enqueue( end );
        }
        finally
        {
            empty.Destroy( );
        }

        var final = display.TryFlush( );
        if ( !final.Succeeded )
        {
            if ( final.WouldBlock )
            {
                _logger.LogDebug( "scroll_passthrough: deferred flush after replay batch." );
            }
            else
            {
                throw display.Lost( "Wayland flush failed after wheel replay." );
            }
        }

        return true;
    }

    private void OnSyncStart( )
    {
        if ( _pendingStarts.TryDequeue( out var callback ) )
        {
            callback.DestroyProxy( );
        }

        _inBatch = true;
        _grabbed = _heldButtons.Count > 0;
        _left = false;
        _pointerLeftDuringBatch = false;
        _keyboardLeftDuringBatch = false;
    }

    private void OnSyncEnd( )
    {
        if ( _pendingEnds.TryDequeue( out var callback ) )
        {
            callback.DestroyProxy( );
        }

        _inBatch = false;
        if ( _pointerLeftDuringBatch )
        {
            _pointerLeftDuringBatch = false;
            DeferredPointerLeave?.Invoke( );
        }

        if ( _keyboardLeftDuringBatch )
        {
            _keyboardLeftDuringBatch = false;
            DeferredKeyboardLeave?.Invoke( );
        }

        if ( _grabbed )
        {
            return;
        }

        if ( _left )
        {
            _strikes = 0;

            return;
        }

        _strikes++;
        if ( _strikes >= StrikesToDisable && _injector is { } injector )
        {
            _logger.LogWarning(
                "scroll_passthrough: off for this session after the compositor kept pointer focus on the overlay through {Strikes} replays in a row; " +
                "the wheel stays with wayscriber.", StrikesToDisable );

            _injector = null;
            injector.Dispose( );
        }
    }

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        DestroyPending( _pendingStarts );
        DestroyPending( _pendingEnds );

        var injector = _injector;
        _injector = null;
        injector?.Dispose( );
    }

    private static void DestroyPending( Queue<WlCallback> callbacks )
    {
        while ( callbacks.TryDequeue( out var callback ) )
        {
            callback.DestroyProxy( );
        }
    }

    private sealed class SyncEvents( WheelReplay owner, bool isStart ) : WlCallback.IEvents
    {
        public void OnDone( uint callbackData )
        {
            if ( isStart )
            {
                owner.OnSyncStart( );
            }
            else
            {
                owner.OnSyncEnd( );
            }
        }
    }
}
