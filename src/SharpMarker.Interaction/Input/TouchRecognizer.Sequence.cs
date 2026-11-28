using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Input;

internal sealed partial class TouchRecognizer
{
    private void Down( TouchSample sample, TouchFrame frame )
    {
        if ( Find( sample.ContactId ) >= 0 )
        {
            return;
        }

        var slot = Array.FindIndex( _contacts, static contact => !contact.Held );
        if ( slot < 0 )
        {
            End( sample.Timestamp, ViewGestureEndReason.Canceled );

            return;
        }

        _contacts[slot] = new( )
        {
            Held = true,
            Id = sample.ContactId,
            Position = sample.Position,
            Down = sample.Position,
            Timestamp = sample.Timestamp
        };

        _count++;
        if ( _count > 1 )
        {
            CancelLongPress( );
        }

        if ( _state == TouchRecognitionState.Idle )
        {
            Begin( sample, frame );
        }
        else if ( CanJoin( sample ) )
        {
            if ( _oneFinger )
            {
                CompleteOneFingerFrame( sample.Timestamp );
            }

            Join( slot );
        }
        else if ( CanAddThird( sample ) )
        {
            _tapFingers = 3;
        }
        else if ( Recognizing )
        {
            // Platform flushes the final two-contact motion before delivering this immediate third down.
            CompleteFrame( sample.Timestamp, frame.Mods );
            End( sample.Timestamp, ViewGestureEndReason.ThirdFinger );
        }
        else if ( _state == TouchRecognitionState.OneCommitted )
        {
            sink.Pointer( _pointer.Translate( sample, _sequence, frame.Mods ) );
        }
        else if ( _state == TouchRecognitionState.OneDeferred )
        {
            CommitPress( );
        }
    }

    private void Begin( TouchSample sample, TouchFrame frame )
    {
        _down = sample;
        _mods = frame.Mods;
        _sequence = frame.Sequence;
        _epoch = frame.CoordinateEpoch;
        var policy = sink.Classify( sample.Position, frame.Mods );
        _oneFinger = _options.OneFingerMovesView && policy is TouchPressPolicy.Provisional or TouchPressPolicy.Deferred;
        _tapEligible = false;
        BeginLongPress( policy );
        if ( _oneFinger )
        {
            _state = TouchRecognitionState.OneMoving;
            _gesture++;
            _previousCentroid = sample.Position;

            return;
        }

        _state = policy switch
        {
            TouchPressPolicy.Provisional => TouchRecognitionState.OneProvisional,
            TouchPressPolicy.Deferred => TouchRecognitionState.OneDeferred,
            _ => TouchRecognitionState.OneCommitted
        };

        if ( _state != TouchRecognitionState.OneDeferred )
        {
            sink.Pointer( _pointer.Translate( sample, _sequence, frame.Mods ) );
        }
    }

    private bool CanJoin( TouchSample sample ) => (IsWaiting || IsOneFingerMove) && _count == 2 &&
        sample.OriginSurface == _down.OriginSurface && sink.OwnsPress( _down.Position, _mods ) &&
        (_oneFinger || IsWithinJoinWindow( sample.Timestamp ));

    private bool IsWithinJoinWindow( long timestamp ) =>
        clock.Elapsed( _down.Timestamp, timestamp ).TotalMilliseconds < TouchThresholds.JoinWindowMs &&
        _contacts[Find( _down.ContactId )].Excursion <= TouchThresholds.TouchSlopLogicalPx;

    private void Join( int slot )
    {
        var moving = _oneFinger && _state == TouchRecognitionState.ViewGesture;
        if ( _state == TouchRecognitionState.OneProvisional )
        {
            sink.RetractPress( );
        }

        _pointer = new( );
        _second = _contacts[slot].Id;
        _state = moving ? TouchRecognitionState.ViewGesture : TouchRecognitionState.JoinCandidate;
        if ( !_oneFinger )
        {
            _gesture++;
        }

        _oneFinger = false;
        _tapFingers = 2;
        _tapEligible = !moving && IsWithinJoinWindow( _contacts[slot].Timestamp );

        ExpireTap( _contacts[slot].Timestamp );

        _joinCentroid = Centroid( );
        _joinSpan = Span( );
        _previousCentroid = _joinCentroid;
        _previousSpan = _joinSpan;
    }

    private void CommitPress( )
    {
        if ( _state == TouchRecognitionState.OneDeferred )
        {
            if ( !sink.OwnsPress( _down.Position, _mods ) )
            {
                _state = TouchRecognitionState.Spent;

                return;
            }

            _state = TouchRecognitionState.OneCommitted;
            sink.Pointer( _pointer.Translate( _down, _sequence, _mods ) );
            var slot = Find( _down.ContactId );
            if ( slot >= 0 && _contacts[slot].Position != _down.Position )
            {
                var moved = _down with { Phase = TouchPhase.Motion, Position = _contacts[slot].Position };
                sink.Pointer( _pointer.Translate( moved, _sequence, _mods ) );
            }
        }

        _state = TouchRecognitionState.OneCommitted;
    }

    private void Up( TouchSample sample, int slot, Modifiers mods )
    {
        if ( ReleaseLongPress( sample, slot, mods ) )
        {
            return;
        }

        if ( _state == TouchRecognitionState.OneDeferred && sample.ContactId == _down.ContactId )
        {
            CommitPress( );
        }

        if ( _state == TouchRecognitionState.TapReleasing )
        {
            ReleaseTap( sample, slot );

            return;
        }

        if ( Recognizing )
        {
            // The final motion transported before an up belongs to this complete physical frame.
            CompleteFrame( sample.Timestamp, mods );
            if ( _state == TouchRecognitionState.JoinCandidate && _tapEligible )
            {
                _state = TouchRecognitionState.TapReleasing;
                _firstRelease = sample.Timestamp;
                ReleaseTap( sample, slot );

                return;
            }

            End( sample.Timestamp, ViewGestureEndReason.Lifted );
        }
        else if ( _state is TouchRecognitionState.OneProvisional or TouchRecognitionState.OneCommitted )
        {
            sink.Pointer( _pointer.Translate( sample, _sequence, mods ) );
            _state = TouchRecognitionState.OneCommitted;
        }

        _contacts[slot].Held = false;
        _count--;
        if ( _count == 0 )
        {
            _state = TouchRecognitionState.Idle;
        }
    }

    private void CompleteFrame( long timestamp, Modifiers mods )
    {
        if ( IsOneFingerMove )
        {
            CompleteOneFingerFrame( timestamp );

            return;
        }

        if ( _state == TouchRecognitionState.TapReleasing || _tapFingers == 3 && _state == TouchRecognitionState.JoinCandidate )
        {
            return;
        }

        if ( !Recognizing )
        {
            sink.Pointer( _pointer.CompleteFrame( timestamp, _sequence, mods ) );

            return;
        }

        var centroid = Centroid( );
        var span = Span( );
        if ( _state == TouchRecognitionState.JoinCandidate )
        {
            if ( !HasStarted( centroid, span ) )
            {
                return;
            }

            _state = TouchRecognitionState.ViewGesture;
            _tapEligible = false;
            sink.View( new ViewGestureStarted( timestamp, _gesture, sink.Owner, _joinCentroid, centroid, Scale( span, false ) ) );
        }
        else if ( centroid != _previousCentroid || span != _previousSpan )
        {
            sink.View( new ViewGestureUpdated( timestamp, _gesture, sink.Owner, _previousCentroid, centroid, Scale( span, true ) ) );
        }

        _previousCentroid = centroid;
        _previousSpan = span;
    }

    private bool HasStarted( Point2 centroid, float span ) => MathF.Abs( span - _joinSpan ) >= TouchThresholds.GestureStartSpanPx ||
        Distance( centroid, _joinCentroid ) >= TouchThresholds.GestureStartCentroidPx;

    private Point2 Centroid( )
    {
        var first = _contacts[Find( _down.ContactId )].Position;
        var second = _contacts[Find( _second )].Position;

        return new( (first.X + second.X) / 2, (first.Y + second.Y) / 2 );
    }

    private float Span( ) => Distance( _contacts[Find( _down.ContactId )].Position, _contacts[Find( _second )].Position );

    private static float Distance( Point2 first, Point2 second ) => (first - second).Length;

    private float Scale( float span, bool incremental )
    {
        if ( span < TouchThresholds.MinimumSpanLogicalPx || _previousSpan < TouchThresholds.MinimumSpanLogicalPx )
        {
            return 1;
        }

        var scale = span / _previousSpan;

        return incremental ? Math.Clamp( scale, TouchThresholds.FrameScaleMinimum, TouchThresholds.FrameScaleMaximum ) : scale;
    }
}
