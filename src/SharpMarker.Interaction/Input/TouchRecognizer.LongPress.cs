using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Input;

internal sealed partial class TouchRecognizer
{
    private bool _longPressEligible;

    private long? _longPressDeadline;

    internal bool LongPressPending => _longPressEligible;

    internal (Point2 Center, float Progress)? LongPressRing( long timestamp )
    {
        if ( !_longPressEligible )
        {
            return null;
        }

        var elapsed = clock.Elapsed( _down.Timestamp, timestamp ).TotalMilliseconds;
        var start = _options.ReducedMotion ? LongPressTiming.HoldMs : LongPressTiming.RingDelayMs;
        if ( elapsed < start )
        {
            return null;
        }

        var progress = ( float ) Math.Clamp( (elapsed - LongPressTiming.RingDelayMs) / LongPressTiming.FillMs, 0, 1 );
        var slot = Find( _down.ContactId );

        return (_contacts[slot].Position, progress);
    }

    private void BeginLongPress( TouchPressPolicy policy )
    {
        _longPressEligible = _options.Gestures && sink.CanLongPress && (policy == TouchPressPolicy.Deferred || _oneFinger);
        var delay = _options.ReducedMotion ? LongPressTiming.HoldMs : LongPressTiming.RingDelayMs;
        _longPressDeadline = _longPressEligible ? clock.After( _down.Timestamp, TimeSpan.FromMilliseconds( delay ) ) : null;
    }

    private void CancelLongPress( )
    {
        _longPressEligible = false;
        _longPressDeadline = null;
    }

    private void TickLongPress( long timestamp )
    {
        if ( !_longPressEligible || _longPressDeadline is not { } due || timestamp < due )
        {
            return;
        }

        var full = clock.After( _down.Timestamp, TimeSpan.FromMilliseconds( LongPressTiming.HoldMs ) );
        if ( timestamp >= full )
        {
            _longPressDeadline = null;

            return;
        }

        var next = clock.After( timestamp, TimeSpan.FromMilliseconds( LongPressTiming.FrameMs ) );
        _longPressDeadline = Math.Min( full, next );
    }

    private bool ReleaseLongPress( TouchSample sample, int slot, Modifiers mods )
    {
        if ( !CanOpenLongPress( sample ) )
        {
            CancelLongPress( );

            return false;
        }

        CancelLongPress( );

        // Retire before dispatch: opening the menu synchronously changes the route lease.
        _contacts[slot].Held = false;
        _count--;
        _state = TouchRecognitionState.Idle;
        _oneFinger = false;
        _pointer = new( );
        sink.RetractPress( );
        sink.LongPress( sample.Timestamp, sample.Position, mods );

        return true;
    }

    private bool CanOpenLongPress( TouchSample sample ) => _longPressEligible && sample.ContactId == _down.ContactId &&
        clock.Elapsed( _down.Timestamp, sample.Timestamp ).TotalMilliseconds >= LongPressTiming.HoldMs &&
        sink.OwnsPress( _down.Position, _mods );
}

file static class LongPressTiming
{
    internal const int RingDelayMs = 200;

    internal const int HoldMs = 500;

    internal const int FillMs = HoldMs - RingDelayMs;

    internal const int FrameMs = 16;
}
