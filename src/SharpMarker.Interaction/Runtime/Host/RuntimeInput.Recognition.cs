using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class RuntimeInput
{
    private readonly InteractionRuntime _owner;

    private TouchRecognizer? _recognizer;

    private SceneId _scene;

    private Size2 _size;

    private Vector2 _surfaceOffset;

    private bool _leaseRevoked;

    private TouchRuntimeOptions Options { get; set; } = new( );

    private bool Enabled => Options.Gestures;

    internal long? Deadline => Enabled ? _recognizer?.Deadline : null;

    internal bool Recognizing => Enabled && _recognizer is { Recognizing: true } or { LongPressPending: true };

    SurfaceId ITouchRecognitionSink.Owner => _owner.Canvas.Id;

    bool ITouchRecognitionSink.CanLongPress => CanRecognize( ) && !HasUnrelatedGesture;

    TouchPressPolicy ITouchRecognitionSink.Classify( Point2 point, Modifiers mods )
    {
        _scene = _owner.State.Scene.Id;
        _size = _owner.State.Viewport.Size;
        _surfaceOffset = _owner.State.Viewport.SurfaceOffset;
        _leaseRevoked = false;

        return _pinch is null && CanRecognize( ) ? TouchPressRouting.Classify( _owner, point, mods ) : TouchPressPolicy.Ordinary;
    }

    private bool CanRecognize( ) => !_owner.CanvasView.Cropping && _owner.Text.Active is null && !_owner.CanvasView.Modal &&
        !_owner.RegionPicking.Picking && !_owner.RegionPicking.Measuring && !_owner.Passthrough.PassingThrough;

    internal bool AcceptsTap( int fingers ) => Enabled && CanRecognize( ) && !HasUnrelatedGesture && fingers switch
    {
        2 => Options.TwoFingerTapUndo,
        3 => Options.ThreeFingerTapRedo,
        _ => false
    };

    private bool HasUnrelatedGesture => _owner.Canvas.HasGesture || _owner.Styles.Active is not null ||
        _owner.Router.Captured is not null || _owner.Router.ButtonsHeld ||
        _owner.ViewMotion.Active && !_owner.Scenes.TouchView.AwaitingSettlement;

    bool ITouchRecognitionSink.OwnsPress( Point2 point, Modifiers mods ) => IsLeaseCurrent( ) &&
        _owner.Router.ResolveLeftPressOwner( point, mods ) == _owner.Canvas.Id;

    private bool IsLeaseCurrent( ) => !_leaseRevoked && CanRecognize( ) && _owner.State.Scene.Id == _scene &&
        _owner.State.Viewport.Size == _size && _owner.State.Viewport.SurfaceOffset == _surfaceOffset;

    private void SurfaceAdded( ISurface surface )
    {
        if ( surface.Traits.HasFlag( SurfaceTraits.Modal ) )
        {
            _leaseRevoked = true;
            _pinch = null;
        }
    }

    void ITouchRecognitionSink.Pointer( TouchPointerEvents events ) => Receive( events );

    void ITouchRecognitionSink.RetractPress( ) => _result = _result.Combine( _owner.Router.RetractPress( ) );

    void ITouchRecognitionSink.View( ViewGestureEvent input ) => HandleRecognized( input );

    void ITouchRecognitionSink.Tap( TouchTap input ) => HandleRecognized( input );

    /// <summary>Deadlines and Escape use the same recognizer as physical input, without allocating on an idle check.</summary>
    internal Outcome Before( InputEvent input )
    {
        ObservePenUse( input );

        if ( _pinch is not null && input is KeyEvent { Key: KeyCode.Escape, Pressed: true } && !_owner.Router.IsGuarded( input ) )
        {
            _pinch = null;

            return _owner.Scenes.TouchView.End( ViewGestureEndReason.Escape ).Combine( Outcome.Consumed );
        }

        if ( !Enabled || _recognizer is null )
        {
            return Outcome.Ignored;
        }

        if ( _recognizer.LongPressPending && input is FocusChanged { Gained: false } or PointerCanceled or PointerLeft )
        {
            _recognizer.End( input.Timestamp, ViewGestureEndReason.Canceled );
        }

        if ( input is Tick )
        {
            if ( _recognizer.LongPressPending )
            {
                _result = _result.Combine( Outcome.Consumed );
            }

            _recognizer.Tick( input.Timestamp );
        }

        if ( input is PointerButton { Pressed: true } or PointerPressRejected )
        {
            _recognizer.CancelTap( );
        }

        if ( input is KeyEvent { Key: KeyCode.Escape, Pressed: true } && Recognizing && !_owner.Router.IsGuarded( input ) )
        {
            _recognizer.End( input.Timestamp, ViewGestureEndReason.Escape );

            return TakeResult( ).Combine( Outcome.Consumed );
        }

        return TakeResult( );
    }

    internal Outcome Settle( )
    {
        var result = Outcome.Ignored;
        if ( HasUncommittedLease && !IsLeaseCurrent( ) )
        {
            _leaseRevoked = true;
            _pinch = null;
            result = _owner.Scenes.TouchView.End( ViewGestureEndReason.OwnerChanged );
            result = result.Combine( EndRecognizer( ViewGestureEndReason.OwnerChanged ) );
        }

        return result.Combine( _owner.Scenes.TouchView.Settle( ) );
    }

    private bool HasUncommittedLease => Recognizing || _owner.Scenes.TouchView.Active || _recognizer is { WaitingForJoin: true };

    /// <summary>A view command wins over touch: release the view lease before the command mutates it, then drain the physical fingers.</summary>
    internal Outcome EndForViewCommand( )
    {
        _pinch = null;
        var result = _owner.Scenes.TouchView.End( ViewGestureEndReason.Command );
        if ( Recognizing )
        {
            result = result.Combine( EndRecognizer( ViewGestureEndReason.Command ) );
        }

        return result;
    }

    /// <summary>
    /// Ends the recognizer and returns what its end did, so the input or command that ended it returns that, not the input after it. What a
    /// touch frame under way had gathered before stays for that frame to return.
    /// </summary>
    private Outcome EndRecognizer( ViewGestureEndReason reason )
    {
        var gathered = TakeResult( );
        _recognizer?.End( _owner.State.Clock.Timestamp, reason );

        var ended = TakeResult( );
        _result = gathered;

        return ended;
    }
}
