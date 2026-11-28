using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Input;

internal enum TouchRecognitionState : byte
{
    Idle, OneProvisional, OneDeferred, OneCommitted, OneMoving, JoinCandidate, ViewGesture, TapReleasing, Spent
}

/// <summary>
/// Pure sequence recognition over ordered physical changes. Host supplies Core policy values and receives effects through an Input contract.
/// Candidate state retains each contact's down point, time and greatest excursion, including travel lost to frame coalescing.
/// </summary>
internal sealed partial class TouchRecognizer( InteractionClock clock, ITouchRecognitionSink sink, TouchRuntimeOptions? options = null )
{
    private readonly TouchRuntimeOptions _options = options ?? new( );

    private readonly Contact[] _contacts = new Contact[TouchThresholds.MaximumContacts];

    private OneFingerTouchAdapter _pointer = new( );

    private TouchRecognitionState _state;

    private long _sequence;

    private long _epoch;

    private long _gesture;

    private TouchSample _down;

    private Modifiers _mods;

    private int _count;

    private int _second;

    private Point2 _joinCentroid;

    private float _joinSpan;

    private Point2 _previousCentroid;

    private float _previousSpan;

    internal long? Deadline
    {
        get
        {
            if ( _longPressEligible )
            {
                return _longPressDeadline;
            }

            if ( !IsWaiting )
            {
                return null;
            }

            return clock.After( _down.Timestamp, TimeSpan.FromMilliseconds( TouchThresholds.JoinWindowMs ) );
        }
    }

    internal bool Recognizing => _state is TouchRecognitionState.OneMoving or TouchRecognitionState.JoinCandidate or
        TouchRecognitionState.ViewGesture or TouchRecognitionState.TapReleasing;

    internal bool WaitingForJoin => IsWaiting;

    internal void Translate( TouchFrame frame )
    {
        if ( _count > 0 && _sequence != frame.Sequence )
        {
            End( frame.Timestamp, ViewGestureEndReason.Epoch );
            Array.Clear( _contacts );
            _count = 0;
            _state = TouchRecognitionState.Idle;
        }

        if ( _count > 0 && _epoch != frame.CoordinateEpoch )
        {
            End( frame.Timestamp, ViewGestureEndReason.Epoch );
            _epoch = frame.CoordinateEpoch;
        }

        foreach ( var sample in frame.Changes )
        {
            Tick( sample.Timestamp );
            Change( sample, frame );
        }

        Tick( frame.Timestamp );

        if ( frame.IsBoundary )
        {
            CompleteFrame( frame.Timestamp, frame.Mods );
        }
    }

    internal void Tick( long timestamp )
    {
        ExpireTap( timestamp );

        TickLongPress( timestamp );

        if ( !_longPressEligible && Deadline is { } deadline && timestamp >= deadline )
        {
            var deferred = _state == TouchRecognitionState.OneDeferred;
            CommitPress( );
            if ( deferred )
            {
                sink.Pointer( _pointer.CompleteFrame( timestamp, _sequence, _mods ) );
            }
        }
    }

    internal void Cancel( TouchCanceled canceled )
    {
        if ( _sequence != canceled.Sequence )
        {
            return;
        }

        if ( _longPressEligible )
        {
            _state = TouchRecognitionState.Spent;
            CancelLongPress( );
        }

        var reason = canceled.Reason switch
        {
            TouchCancelReason.PageEdge => ViewGestureEndReason.PageEdge,
            TouchCancelReason.SurfaceRetargeted => ViewGestureEndReason.Epoch,
            _ => ViewGestureEndReason.Canceled
        };

        if ( canceled.Reason == TouchCancelReason.PageEdge )
        {
            if ( _state == TouchRecognitionState.OneDeferred )
            {
                CommitPress( );
            }

            CompleteFrame( canceled.Timestamp, canceled.Mods );
        }

        if ( Recognizing )
        {
            End( canceled.Timestamp, reason );
        }
        else
        {
            sink.Pointer( _pointer.Cancel( canceled ) );
        }

        if ( canceled.Reason is TouchCancelReason.PageEdge or TouchCancelReason.SurfaceRetargeted )
        {
            _state = TouchRecognitionState.Spent;
            _pointer = new( );

            return;
        }

        Array.Clear( _contacts );
        _count = 0;
        _state = TouchRecognitionState.Idle;
    }

    /// <summary>External route/coordinate changes settle an active view and drain the remaining physical fingers.</summary>
    internal void End( long timestamp, ViewGestureEndReason reason )
    {
        CancelLongPress( );
        var previous = _state;
        _state = _count == 0 ? TouchRecognitionState.Idle : TouchRecognitionState.Spent;
        if ( previous == TouchRecognitionState.ViewGesture )
        {
            sink.View( new ViewGestureEnded( timestamp, _gesture, sink.Owner, reason ) );
        }
        else if ( previous is TouchRecognitionState.OneProvisional or TouchRecognitionState.OneCommitted )
        {
            sink.Pointer( _pointer.Cancel( new( timestamp, _sequence, TouchCancelReason.SurfaceGone, true ) ) );
        }

        _pointer = new( );
    }

    private void Change( TouchSample sample, TouchFrame frame )
    {
        if ( sample.Phase == TouchPhase.Down )
        {
            Down( sample, frame );

            return;
        }

        var slot = Find( sample.ContactId );
        if ( slot < 0 )
        {
            return;
        }

        _contacts[slot].Position = sample.Position;
        var excursion = MathF.Max( sample.GreatestExcursion, Distance( _contacts[slot].Down, sample.Position ) );
        _contacts[slot].Excursion = MathF.Max( _contacts[slot].Excursion, excursion );
        if ( _contacts[slot].Excursion > TouchThresholds.TouchSlopLogicalPx )
        {
            _tapEligible = false;
            CancelLongPress( );
        }

        ExpireTap( sample.Timestamp );

        if ( sample.ContactId == _down.ContactId && IsWaiting && _contacts[slot].Excursion > TouchThresholds.TouchSlopLogicalPx )
        {
            CommitPress( );
        }

        if ( sample.Phase == TouchPhase.Up )
        {
            Up( sample, slot, frame.Mods );

            return;
        }

        if ( _state is TouchRecognitionState.OneProvisional or TouchRecognitionState.OneCommitted )
        {
            sink.Pointer( _pointer.Translate( sample, _sequence, frame.Mods ) );
        }
    }

    private bool IsWaiting => _state is TouchRecognitionState.OneProvisional or TouchRecognitionState.OneDeferred;

    private int Find( int id )
    {
        for ( var index = 0; index < _contacts.Length; index++ )
        {
            if ( _contacts[index].Held && _contacts[index].Id == id )
            {
                return index;
            }
        }

        return -1;
    }

    private struct Contact
    {
        internal bool Held;

        internal int Id;

        internal Point2 Position;

        internal Point2 Down;

        internal long Timestamp;

        internal float Excursion;
    }
}
