using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class RuntimeInput
{
    private sealed record Pinch( long Id, Point2 Anchor, float Scale );

    private Pinch? _pinch;

    private long _nextPinch;

    private Outcome HandlePinch( TouchpadPinchEvent input )
    {
        if ( input is TouchpadPinchStarted started )
        {
            return StartPinch( started );
        }

        if ( _pinch is not { } pinch )
        {
            return Outcome.Consumed;
        }

        if ( input is TouchpadPinchEnded ended )
        {
            _pinch = null;
            var reason = ended.Canceled ? ViewGestureEndReason.Canceled : ViewGestureEndReason.Lifted;

            return _handle( new ViewGestureEnded( input.Timestamp, pinch.Id, _owner.Canvas.Id, reason ) );
        }

        if ( input is TouchpadPinchUpdated updated && float.IsFinite( updated.Scale ) && updated.Scale > 0 )
        {
            _pinch = pinch with { Scale = updated.Scale };
            var scale = updated.Scale / pinch.Scale;

            return _handle( new ViewGestureUpdated( input.Timestamp, pinch.Id, _owner.Canvas.Id, pinch.Anchor, pinch.Anchor, scale ) );
        }

        return Outcome.Consumed;
    }

    private Outcome StartPinch( TouchpadPinchStarted input )
    {
        if ( !CanStartPinch( input ) )
        {
            return Outcome.Consumed;
        }

        _scene = _owner.State.Scene.Id;
        _size = _owner.State.Viewport.Size;
        _surfaceOffset = _owner.State.Viewport.SurfaceOffset;
        _leaseRevoked = false;
        _pinch = new( --_nextPinch, input.Position, 1 );

        return _handle( new ViewGestureStarted( input.Timestamp, _pinch.Id, _owner.Canvas.Id, input.Position, input.Position, 1 ) );
    }

    private bool CanStartPinch( TouchpadPinchStarted input ) => _owner.State.Config.Touch.TouchpadPinch &&
        input.Fingers >= TouchpadPinchLimits.MinimumFingers && CanRecognize( ) && !Recognizing && !HasUnrelatedGesture && _pinch is null &&
        TouchPressRouting.Classify( _owner, input.Position, Modifiers.None ) is not TouchPressPolicy.Ordinary;
}
