using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Input;

internal sealed partial class TouchRecognizer
{
    private bool _tapEligible;

    private int _tapFingers;

    private long _firstRelease;

    private bool _oneFinger;

    private bool IsOneFingerMove => _oneFinger && _state is TouchRecognitionState.OneMoving or TouchRecognitionState.ViewGesture;

    /// <summary>An intervening pointer press permanently retires a releasing tap, even if that pointer lifts before the last finger.</summary>
    internal void CancelTap( )
    {
        CancelLongPress( );
        _tapEligible = false;
        if ( _state == TouchRecognitionState.TapReleasing )
        {
            _state = TouchRecognitionState.Spent;
        }
    }

    private bool CanAddThird( TouchSample sample ) => _options.ThreeFingerTapRedo && _count == 3 &&
        _state == TouchRecognitionState.JoinCandidate && _tapEligible && sample.OriginSurface == _down.OriginSurface &&
        clock.Elapsed( _down.Timestamp, sample.Timestamp ).TotalMilliseconds <= TouchThresholds.TapDurationMs;

    private void ExpireTap( long timestamp )
    {
        if ( IsTapExpired( timestamp ) )
        {
            _tapEligible = false;
        }

        if ( !_tapEligible && _state == TouchRecognitionState.TapReleasing )
        {
            _state = TouchRecognitionState.Spent;
        }
    }

    private bool IsTapExpired( long timestamp )
    {
        if ( clock.Elapsed( _down.Timestamp, timestamp ).TotalMilliseconds > TouchThresholds.TapDurationMs )
        {
            return true;
        }

        return _state == TouchRecognitionState.TapReleasing &&
               clock.Elapsed( _firstRelease, timestamp ).TotalMilliseconds > TouchThresholds.TapReleaseSpreadMs;
    }

    private void ReleaseTap( TouchSample sample, int slot )
    {
        _contacts[slot].Held = false;
        _count--;
        if ( _count != 0 )
        {
            return;
        }

        // Retire recognition before calling Host: the command may synchronously settle touch and publish a new session.
        _state = TouchRecognitionState.Idle;
        var enabled = _tapFingers == 2 ? _options.TwoFingerTapUndo : _options.ThreeFingerTapRedo;
        if ( _tapEligible && enabled && sink.OwnsPress( _down.Position, _mods ) )
        {
            sink.Tap( new( sample.Timestamp, _tapFingers, _gesture, sink.Owner, _joinCentroid ) );
        }
    }

    private void CompleteOneFingerFrame( long timestamp )
    {
        var slot = Find( _down.ContactId );
        if ( slot < 0 )
        {
            return;
        }

        var contact = _contacts[slot];
        if ( _state == TouchRecognitionState.OneMoving )
        {
            if ( contact.Excursion <= TouchThresholds.TouchSlopLogicalPx )
            {
                return;
            }

            _state = TouchRecognitionState.ViewGesture;
            sink.View( new ViewGestureStarted( timestamp, _gesture, sink.Owner, _down.Position, contact.Position, 1 ) );
        }
        else if ( contact.Position != _previousCentroid )
        {
            sink.View( new ViewGestureUpdated( timestamp, _gesture, sink.Owner, _previousCentroid, contact.Position, 1 ) );
        }

        _previousCentroid = contact.Position;
    }
}
