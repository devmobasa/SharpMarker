using SharpMarker.Config;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class RuntimeInput
{
    private long? _sequence;

    private bool _neverDraw;

    private bool _dropPress;

    private TouchConfig? _settings;

    /// <summary>Platform increments the sequence only after every admitted finger has lifted. Reloads cannot change a held sequence.</summary>
    private void StartSequence( TouchFrame frame )
    {
        if ( _sequence == frame.Sequence || !HasDown( frame ) )
        {
            return;
        }

        _sequence = frame.Sequence;
        _dropPress = false;
        var touch = _owner.State.Config.Touch;
        var reducedMotion = _owner.CanvasView.MotionReduced;
        if ( ReferenceEquals( touch, _settings ) && Options.ReducedMotion == reducedMotion )
        {
            return;
        }

        _recognizer?.End( frame.Timestamp, ViewGestureEndReason.Epoch );
        _recognizer = null;
        _settings = touch;
        var gestures = touch.Gestures == true;
        _neverDraw = touch.FingerDrawing == FingerDrawing.Never;
        Options = new( gestures, touch.TwoFingerTapUndo, touch.ThreeFingerTapRedo, _neverDraw && gestures, reducedMotion );
    }

    private static bool HasDown( TouchFrame frame )
    {
        foreach ( var sample in frame.Changes )
        {
            if ( sample.Phase == TouchPhase.Down )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Never still admits chrome clicks. A canvas press and its remaining pointer events never reach the tool or router capture.</summary>
    private Outcome ReceivePointer( InputEvent input )
    {
        if ( _neverDraw && input is PointerButton { Pressed: true } press &&
             _owner.Router.ResolveLeftPressOwner( press.Position, press.Mods ) == _owner.Canvas.Id )
        {
            _dropPress = true;
        }

        if ( _dropPress )
        {
            if ( input is PointerButton { Pressed: false } or PointerCanceled or PointerLeft )
            {
                _dropPress = false;
            }

            return Outcome.Consumed;
        }

        DeliveringFingerPointer = true;

        try
        {
            return _handle( input );
        }
        finally
        {
            DeliveringFingerPointer = false;
        }
    }
}
