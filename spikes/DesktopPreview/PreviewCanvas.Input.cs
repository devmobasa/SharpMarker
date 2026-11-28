using System.Diagnostics;
using Avalonia.Input;
using SharpMarker.Interaction;
using MouseButton = SharpMarker.Interaction.Input.MouseButton;
using Point2 = SharpMarker.Domain.Point2;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewCanvas
{
    private IPointer? _pointer;

    private PreviewDisplayInput? _displayInput;

    private PreviewInputOutput? _inputOutput;

    private bool OwnsKeyboard => _displayInput is null || _displayInput.OwnsKeyboard( _inputOutput );

    internal void SetInputOutput( PreviewDisplayInput input, PreviewInputOutput? output )
    {
        _displayInput = input;
        _inputOutput = output;
    }

    protected override void OnPointerPressed( PointerPressedEventArgs e )
    {
        base.OnPointerPressed( e );
        if ( CanAcceptInput )
        {
            Button( e, pressed: true );
        }
    }

    protected override void OnPointerReleased( PointerReleasedEventArgs e )
    {
        base.OnPointerReleased( e );
        if ( CanAcceptInput )
        {
            Button( e, pressed: false );
        }
    }

    protected override void OnPointerMoved( PointerEventArgs e )
    {
        base.OnPointerMoved( e );
        if ( !CanAcceptInput )
        {
            return;
        }

        PreviewInputOutput? target = null;
        if ( _displayInput is { } input )
        {
            var unownedPress = !input.HasContact && AnyButtonHeld( e.GetCurrentPoint( this ).Properties );
            target = input.PointerTarget( _inputOutput, e.Pointer, unownedPress );
            if ( target is null )
            {
                return;
            }
        }

        PointerEvents++;
        var log = PreviewFrameEvents.Log;
        var trace = log.IsTracingFrames ? log : null;
        var mods = PreviewKeys.TranslateModifiers( e.KeyModifiers );
        var repaint = false;
        foreach ( var point in e.GetIntermediatePoints( this ) )
        {
            PointerSamples++;
            trace?.PointerSample( Stopwatch.GetTimestamp( ), ( long ) e.Timestamp, PointerSamples );
            repaint |= _session.Handle( new PointerMoved( _session.Now, Map( point, target ), Buttons( point.Properties ), mods ) ).RequestsFrame;
        }

        repaint |= _session.Handle( new PointerFrame( _session.Now ) ).RequestsFrame;
        if ( repaint )
        {
            RequestFrame( );
        }
        else
        {
            RefreshTextInput( );
        }

        e.Handled = true;
    }

    protected override void OnPointerWheelChanged( PointerWheelEventArgs e )
    {
        base.OnPointerWheelChanged( e );
        if ( !CanAcceptInput )
        {
            return;
        }

        var target = _displayInput?.PointerTarget( _inputOutput, e.Pointer );
        if ( _displayInput is not null && target is null )
        {
            return;
        }

        var position = Map( e.GetCurrentPoint( this ), target );
        var mods = PreviewKeys.TranslateModifiers( e.KeyModifiers );
        if ( e.Delta.Y != 0 )
        {
            _session.Handle( new Scrolled( _session.Now, position, ScrollAxis.Vertical, ( float ) e.Delta.Y, ScrollSource.Unknown, mods ) );
        }

        if ( e.Delta.X != 0 )
        {
            _session.Handle( new Scrolled( _session.Now, position, ScrollAxis.Horizontal, ( float ) e.Delta.X, ScrollSource.Unknown, mods ) );
        }

        RequestFrame( );
        e.Handled = true;
    }

    protected override void OnPointerExited( PointerEventArgs e )
    {
        base.OnPointerExited( e );
        if ( !CanAcceptInput || _displayInput is not null && _displayInput.PointerTarget( _inputOutput, e.Pointer ) is null )
        {
            return;
        }

        _session.Handle( new PointerLeft( _session.Now ) );
        RequestFrame( );
    }

    protected override void OnPointerCaptureLost( PointerCaptureLostEventArgs e )
    {
        base.OnPointerCaptureLost( e );
        if ( !CanAcceptInput || _displayInput is not null && !_displayInput.CancelCapture( _inputOutput, e.Pointer ) )
        {
            return;
        }

        _session.Handle( new PointerCanceled( _session.Now ) );
        _pointer = null;
        RequestFrame( );
    }

    protected override void OnGotFocus( FocusChangedEventArgs e )
    {
        base.OnGotFocus( e );
        if ( !CanAcceptInput || !OwnsKeyboard )
        {
            return;
        }

        _session.Handle( new FocusChanged( _session.Now, true, false, true ) );
        RequestFrame( );
    }

    protected override void OnLostFocus( FocusChangedEventArgs e )
    {
        base.OnLostFocus( e );
        if ( !OwnsKeyboard )
        {
            return;
        }

        if ( InputCancellationRequested is { } cancel )
        {
            cancel( );
        }
        else
        {
            CancelInput( );
        }
    }

    internal void CancelControlsInput( )
    {
        // The overlay can already own a new contact when the controls have nothing to cancel.
        if ( Keys.HasActiveHolds( PreviewKeyReceiver.Controls ) )
        {
            CancelInput( );
        }
    }

    internal void DeactivateApplication( )
    {
        var hadActiveHolds = Keys.HasActiveHolds( );
        Keys.DeactivateApplication( );
        if ( hadActiveHolds )
        {
            CancelInput( );
        }
    }

    internal bool RouteControlsKey( KeyEventArgs args, bool pressed, bool canStart )
    {
        var route = Keys.RouteControls( _session, args, pressed, canStart );
        FinishKeyRouting( args, route );

        return route != PreviewKeyRoute.Ignored;
    }

    protected override void OnKeyDown( KeyEventArgs e )
    {
        base.OnKeyDown( e );
        Key( e, true );
    }

    protected override void OnKeyUp( KeyEventArgs e )
    {
        base.OnKeyUp( e );
        Key( e, false );
    }

    protected override void OnTextInput( TextInputEventArgs e )
    {
        base.OnTextInput( e );
        if ( !CanAcceptInput || !OwnsKeyboard || !_session.Controller.Router.AcceptsText || string.IsNullOrEmpty( e.Text ) )
        {
            return;
        }

        _session.Handle( new TextCommit( _session.Now, e.Text, 0, 0 ) );
        e.Handled = true;
        RequestFrame( );
    }

    private void Key( KeyEventArgs e, bool pressed )
    {
        var nativeText = pressed && IsNativeTextKey( e );
        if ( nativeText )
        {
            e.Handled = false;
        }

        var canStart = pressed && CanAcceptInput && OwnsKeyboard && !nativeText && e is not { Key: Avalonia.Input.Key.Q, KeyModifiers: KeyModifiers.Meta };
        var route = Keys.RouteCanvas( _session, e, pressed, canStart );
        FinishKeyRouting( e, route );
    }

    private void FinishKeyRouting( KeyEventArgs args, PreviewKeyRoute route )
    {
        if ( route == PreviewKeyRoute.Ignored )
        {
            return;
        }

        // Avalonia.Native emits committed text only when KeyDown is left unhandled.
        args.Handled = route != PreviewKeyRoute.Text;
        if ( route is PreviewKeyRoute.Delivered or PreviewKeyRoute.Text )
        {
            RequestFrame( );
        }
    }

    private void Button( PointerEventArgs e, bool pressed )
    {
        var point = e.GetCurrentPoint( this );
        var button = point.Properties.PointerUpdateKind switch
        {
            PointerUpdateKind.RightButtonPressed or PointerUpdateKind.RightButtonReleased => MouseButton.Right,
            PointerUpdateKind.MiddleButtonPressed or PointerUpdateKind.MiddleButtonReleased => MouseButton.Middle,
            PointerUpdateKind.XButton1Pressed or PointerUpdateKind.XButton1Released => MouseButton.Back,
            PointerUpdateKind.XButton2Pressed or PointerUpdateKind.XButton2Released => MouseButton.Forward,
            _ => MouseButton.Left
        };
        var position = Position( point );
        if ( _displayInput is not null && !_displayInput.TryButton( _inputOutput, e.Pointer, button, pressed, position, out position ) )
        {
            return;
        }

        if ( pressed )
        {
            Focus( );
            _pointer = e.Pointer;
            e.Pointer.Capture( this );
        }

        _session.Handle( new PointerButton( _session.Now, position, button, pressed, PreviewKeys.TranslateModifiers( e.KeyModifiers ) ) );
        _session.Handle( new PointerFrame( _session.Now ) );
        if ( !pressed && _displayInput?.HasContact != true )
        {
            e.Pointer.Capture( null );
            _pointer = null;
        }

        RequestFrame( );
        e.Handled = true;
    }

    private Point2 Map( PointerPoint point, PreviewInputOutput? target ) =>
        target is null ? Position( point ) : target.MapFrom( _inputOutput!, Position( point ) );

    private static bool AnyButtonHeld( PointerPointProperties properties ) =>
        properties.IsLeftButtonPressed || properties.IsRightButtonPressed || properties.IsMiddleButtonPressed ||
        properties.IsXButton1Pressed || properties.IsXButton2Pressed;

    private static Point2 Position( PointerPoint point ) => new( ( float ) point.Position.X, ( float ) point.Position.Y );

    private static PointerButtons Buttons( PointerPointProperties properties )
    {
        var held = PointerButtons.None;
        if ( properties.IsLeftButtonPressed )
        {
            held |= PointerButtons.Left;
        }

        if ( properties.IsRightButtonPressed )
        {
            held |= PointerButtons.Right;
        }

        if ( properties.IsMiddleButtonPressed )
        {
            held |= PointerButtons.Middle;
        }

        return held;
    }
}
