using CursorShape;
using global::Wayland;
using global::Wayland.SourceGenerator;
using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using TextInputUnstable;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Platform.Wayland;

internal sealed partial class SeatInput
{
    private void Rebind( )
    {
        RebindTablet( );
        RebindPointer( );

        if ( _touch != _connection.Touch )
        {
            CancelTouch( reason: TouchCancelReason.DeviceLost );
            _touch = _connection.Touch;
            if ( _touch is not null )
            {
                _touch.Events = this;
            }
        }

        if ( _keyboard != _connection.Keyboard )
        {
            StopRepeat( );
            _drawingKeyboard.Focused = false;
            _layout.Current?.UpdateModifiers( 0, 0, 0, 0 );
            _keyboard = _connection.Keyboard;
            _ime?.Dispose( );
            _ime = null;
            if ( _keyboard is not null )
            {
                _keyboard.Events = this;
                if ( _connection is { TextInputs: not null, Seat: not null } )
                {
                    _ime = new( _connection.TextInputs.GetTextInput( _connection.Seat ), _surface.Surface, _dispatch, _time );
                }
            }
            else
            {
                _dispatch( new FocusChanged( Now, true, false, false ) );
            }
        }
    }

    private void RebindPointer( )
    {
        if ( !_pinch.Rebind( ) )
        {
            return;
        }

        var mouseContact = _contact is SeatContact.Mouse;
        ForgetMouseShortcuts( );
        _cursor?.Destroy( );
        _cursor = null;
        _entered = false;
        _motion = false;
        Take( new( ContactStep.MouseLost ) );
        _swallowed = PointerButtons.None;

        if ( _pinch.Pointer is not null )
        {
            _pinch.Pointer.Events = this;
            _cursor = _connection.CursorShapes?.GetPointer( _pinch.Pointer );
        }
        else if ( _contact is not SeatContact.Finger && !HasTabletFocus )
        {
            // The mouse going away takes nothing from a finger still down; with none, nothing hovers once it lifts.
            _lastPosition = null;
            _dispatch( new FocusChanged( Now, false, true, false ) );
        }

        if ( mouseContact && HasTabletFocus )
        {
            _dispatch( new PointerCanceled( Now ) );
            ReturnToHover( );
        }
    }

    internal void SetCursor( string name )
    {
        _cursorName = name;
        RefreshTabletCursors( );

        if ( !_entered || _cursor is null || _sentCursor == name || _cursorHidden )
        {
            return;
        }

        _cursor.SetShape( _enterSerial, CursorShapeMapping.ShapeFor( name ) );
        _sentCursor = name;
    }

    /// <summary>
    /// Hides the pointer while a capture frame shows: a compositor that draws a software cursor puts it in its captures, where the
    /// eyedropper would sample the crosshair instead of the screen. Only devices whose shape this seat can restore are hidden. The request
    /// also applies to tools arriving during the capture and to replacement pointers.
    /// </summary>
    internal void HideCursor( bool hidden )
    {
        if ( _cursorHidden == hidden )
        {
            return;
        }

        _cursorHidden = hidden;
        _sentCursor = null;
        RefreshTabletCursors( );
        if ( _cursor is null )
        {
            return;
        }

        if ( hidden && _entered )
        {
            _pinch.Pointer!.SetCursor( _enterSerial, null, 0, 0 );
        }
        else
        {
            SetCursor( _cursorName );
        }
    }

    internal void EnableText( Rect2? rect, string surrounding = "", int caret = -1, int anchor = -1 )
    {
        _textRect = rect;
        _surrounding = surrounding;
        _textCaret = caret;
        _textAnchor = anchor;
        _ime?.Configure( _drawingKeyboard.Focused && _surface.AcceptsInput ? rect : null, surrounding, caret: caret, anchor: anchor );
    }

    public void OnEnter( uint serial, WlSurface surface, WlFixed x, WlFixed y )
    {
        var crossing = _leaving is not null;
        _leaving = null;
        var place = PlaceOf( surface );
        if ( place is not { } offset )
        {
            if ( crossing )
            {
                Leave( );
            }

            _entered = false;

            return;
        }

        _entered = true;
        _pointerSurface = surface;
        _enterSerial = serial;
        _sentCursor = null;
        _local = new( ( float ) ( double ) x, ( float ) ( double ) y );
        _position = _local + offset;
        PointerMotions++;
        _mouseHover = ++_hoverSequence;
        if ( _cursorHidden && _cursor is not null )
        {
            _pinch.Pointer!.SetCursor( serial, null, 0, 0 );
        }

        SetCursor( _cursorName );

        // Moving on from another of the overlay's monitors is no new arrival.
        if ( !crossing )
        {
            _dispatch( new FocusChanged( Now, false, true, true ) );
        }

        // Where the pointer rests is known from the enter, so it goes out as motion with the frame: a ruler or a hover that starts before
        // the pointer moves starts there.
        _motion = _surface.AcceptsInput;
    }

    /// <summary>
    /// Across several monitors a leave waits until the events read with it are handled: moving from one of the overlay's monitors to the
    /// next sends a leave and an enter together, and that is not leaving the overlay. On one monitor it is handled at once.
    /// </summary>
    public void OnLeave( uint serial, WlSurface surface )
    {
        if ( PlaceOf( surface ) is null || surface != _pointerSurface )
        {
            return;
        }

        if ( _places is not null )
        {
            _leaving = surface;

            return;
        }

        Leave( );
    }

    private void Leave( )
    {
        // The pointer leaving takes nothing from a finger still down: its stroke goes on. Where the pointer was is forgotten, and so are
        // presses swallowed meanwhile, whose releases may now never come.
        _swallowed = PointerButtons.None;
        _pointerSurface = null;
        ForgetMouseShortcuts( );
        if ( HasFingerOrPen )
        {
            _entered = false;
            _motion = false;

            return;
        }

        FlushFrame( );
        var mouseContact = _contact is SeatContact.Mouse;
        _entered = false;
        Take( new( ContactStep.MouseLost ) );
        if ( mouseContact && HasTabletFocus )
        {
            _dispatch( new PointerCanceled( Now ) );
        }

        ReturnToHover( );
    }

    public void OnMotion( uint time, WlFixed x, WlFixed y )
    {
        // Followed while a finger is down too, and sent once it lifts.
        if ( !_entered || !_surface.AcceptsInput || _pointerSurface is null )
        {
            return;
        }

        // A held button keeps the motion on the surface it began on, past its edge, so the place stays that surface's.
        var local = new Point2( ( float ) ( double ) x, ( float ) ( double ) y );
        var position = local + (PressPlace ?? PlaceOf( _pointerSurface ) ?? default);
        EndPressAtPageEdge( position );
        _local = local;
        _position = position;
        PointerMotions++;
        if ( _contact is not SeatContact.Mouse )
        {
            _mouseHover = ++_hoverSequence;
        }

        _motion = true;
    }

    public void OnButton( uint serial, uint time, uint button, WlPointer.ButtonStateEnum state )
    {
        FlushFrame( );
        if ( !_fingers.TryAdmitMouseButton( _entered, button, state == WlPointer.ButtonStateEnum.Pressed, out var mapped ) )
        {
            return;
        }

        if ( EvdevButtons.IsSide( mapped ) )
        {
            SideButton( mapped, state == WlPointer.ButtonStateEnum.Pressed );

            return;
        }

        var flag = EvdevButtons.Flag( mapped );

        var pressed = state == WlPointer.ButtonStateEnum.Pressed;
        if ( HasFingerOrPen || !pressed && _swallowed.HasFlag( flag ) )
        {
            _swallowed = _fingers.RejectMouseButton( _swallowed, flag, pressed );

            return;
        }

        // A fresh press is the button's own again, whatever became of a swallowed one.
        _swallowed &= ~flag;

        // A press on another monitor that would open something, such as a text edit or a menu, or one made while something is open on the
        // toolbar's monitor, goes nowhere: the toolbar moves there first, closing what was open. Strokes act at once.
        if ( pressed && IsPressElsewhereRefused( mapped ) )
        {
            _swallowed = _fingers.RejectMouseButton( _swallowed, flag, pressed );
            _pressedElsewhere = (_pointerSurface, true);

            return;
        }

        DispatchMotion( _position, _contact.Held );
        Take( pressed ? new( ContactStep.MousePressed, flag, PlaceToFix( ) ) : new( ContactStep.MouseReleased, flag ) );

        _surface.NotePress( pressed );

        _dispatch( new PointerButton( Now, _position, mapped, pressed, Mods ) );
        if ( !pressed )
        {
            _surface.Input( );
            if ( !HasContact )
            {
                ReturnToHover( );
            }
        }
    }

    /// <summary>
    /// A side button is a shortcut, not a drawing button: it takes no part in the held flags, the swallowed presses or the touch
    /// arbitration, so it neither blocks a finger nor is dropped while one is down.
    /// </summary>
    private void SideButton( MouseButton button, bool pressed )
    {
        _surface.NotePress( pressed );

        var flag = EvdevButtons.Flag( button );
        _shortcutButtons = pressed ? _shortcutButtons | flag : _shortcutButtons & ~flag;
        _dispatch( new PointerButton( Now, _position, button, pressed, Mods ) );
        if ( !pressed )
        {
            _surface.Input( );
        }
    }

    /// <summary>
    /// The pointer leaving or the mouse going away takes its held side buttons' releases elsewhere. Their holds are reported lost, not
    /// released, so a held command ends without a tap or a choice; a tablet or touch contact that still owns input goes on.
    /// </summary>
    private void ForgetMouseShortcuts( )
    {
        if ( _shortcutButtons == PointerButtons.None )
        {
            return;
        }

        _shortcutButtons = PointerButtons.None;
        _dispatch( new MouseShortcutsLost( Now ) );
    }

    private void Axis( WlPointer.AxisEnum axis, float steps, int precision )
    {
        if ( !_entered || !_surface.AcceptsInput || HasFingerOrPen )
        {
            return;
        }

        _scroll.Add( axis, steps, precision );
    }

    public void OnAxis( uint time, WlPointer.AxisEnum axis, WlFixed value ) => Axis( axis, ( float ) ( double ) value / 15, SeatScroll.ContinuousPrecision );

    public void OnAxisDiscrete( WlPointer.AxisEnum axis, int discrete ) => Axis( axis, discrete, SeatScroll.DiscretePrecision );

    public void OnAxisValue120( WlPointer.AxisEnum axis, int value120 ) => Axis( axis, value120 / 120f, SeatScroll.Value120Precision );

    public void OnAxisSource( WlPointer.AxisSourceEnum source ) => _scroll.Source = ( ScrollSource ) (( int ) source + 1);

    public void OnAxisStop( uint time, WlPointer.AxisEnum axis ) => FlushFrame( );

    public void OnAxisRelativeDirection( WlPointer.AxisEnum axis, WlPointer.AxisRelativeDirectionEnum direction )
    {
    }

    public void OnFrame( ) => FlushFrame( );

    /// <summary>Sends what the events read so far left pending, a leave from the overlay's monitors last.</summary>
    internal void Flush( )
    {
        FlushFrame( );
        if ( _leaving is not null )
        {
            _leaving = null;
            Leave( );
        }
    }

    private void FlushFrame( )
    {
        if ( _motion && !HasFingerOrPen )
        {
            _motion = false;
            DispatchMotion( _position, _contact.Held, force: _contact is SeatContact.Mouse );
        }

        _scroll.Flush( );
    }
}
