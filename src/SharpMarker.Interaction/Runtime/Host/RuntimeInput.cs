using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Consumes physical touch before the router, HUD and action accounting; translated events re-enter the ordinary pointer path.</summary>
internal sealed partial class RuntimeInput : ITouchRecognitionSink
{
    private OneFingerTouchAdapter _touch = new( );

    private readonly Func<InputEvent, Outcome> _handle;

    private readonly Action<TouchPointerEvents> _receive;

    internal bool HasTouched { get; private set; }

    internal bool HasUsedPen { get; private set; }

    /// <summary>Pen relevance survives proximity out and overlay hides, like the run's first finger contact.</summary>
    private void ObservePenUse( InputEvent input )
    {
        if ( input is StylusProximity { Near: true } or PointerButton { Pressed: true, Pressure: not null } or PointerMoved { Pressure: not null } )
        {
            HasUsedPen = true;
        }
    }

    internal bool DeliveringFingerPointer { get; private set; }

    private Outcome _result = Outcome.Ignored;

    internal RuntimeInput( InteractionRuntime owner )
    {
        _owner = owner;
        _handle = owner.Handle;
        _receive = Receive;
        owner.State.Surfaces.Added += SurfaceAdded;
    }

    /// <summary>Whether an input is something the user did, which parts two clicks.</summary>
    internal static bool IsUserAction( InputEvent input ) => input is PointerButton
        or Scrolled
        or TextPreedit
        or TextCommit
        or FocusChanged
        or PointerLeft
        or PointerCanceled
        or MouseShortcutsLost
        or KeyEvent { Pressed: true, Repeat: false };

    /// <summary>A controller survives hiding; its retired seat and contact identities do not.</summary>
    internal Outcome EndShowing( )
    {
        _recognizer?.End( _owner.State.Clock.Timestamp, ViewGestureEndReason.Hidden );
        _recognizer = null;
        _touch = new( );
        _sequence = null;
        _pinch = null;
        _dropPress = false;

        return TakeResult( ).Combine( _owner.Scenes.TouchView.End( ViewGestureEndReason.Hidden ) );
    }

    internal Outcome Handle( InputEvent input )
    {
        _result = Outcome.Ignored;

        if ( input is TouchpadPinchEvent pinch )
        {
            return _owner.SettleAfterChange( HandlePinch( pinch ) );
        }

        if ( input is PointerPressRejected )
        {
            return Before( input );
        }

        if ( input is TouchFrame starting )
        {
            HasTouched = true;
            StartSequence( starting );
        }

        if ( Enabled )
        {
            _recognizer ??= new( _owner.State.Clock, this, Options );
            if ( input is TouchFrame recognized )
            {
                _recognizer.Translate( recognized );
            }
            else if ( input is TouchCanceled canceledTouch )
            {
                _recognizer.Cancel( canceledTouch );
            }

            return _owner.SettleAfterChange( TakeResult( ) );
        }

        if ( input is TouchFrame frame )
        {
            _touch.Translate( frame, _receive );
        }
        else if ( input is TouchCanceled canceled )
        {
            Receive( _touch.Cancel( canceled ) );
        }

        var result = _result;
        _result = Outcome.Ignored;

        return result;
    }

    private Outcome TakeResult( )
    {
        var result = _result;
        _result = Outcome.Ignored;

        return result;
    }

    /// <summary>
    /// Runs what a touch frame recognized through the runtime, after what the frame recognized before it. The runtime's own pass takes the
    /// result accumulated so far and returns it with its own, so that result is set aside first and every effect is returned once.
    /// </summary>
    private void HandleRecognized( InputEvent input )
    {
        var earlier = TakeResult( );
        _result = earlier.Combine( _handle( input ) );
    }

    private void Receive( TouchPointerEvents events )
    {
        if ( events.First is { } first )
        {
            _result = _result.Combine( ReceivePointer( first ) );
        }

        if ( events.Second is { } second )
        {
            _result = _result.Combine( ReceivePointer( second ) );
        }
    }
}
