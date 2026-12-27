using global::Wayland;
using Wayscriber.Domain;
using Wayscriber.Interaction.Input;

namespace Wayscriber.Platform.Wayland;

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

        Keyboard.Rebind( );
    }

    private void RebindPointer( )
    {
        if ( !_pinch.Rebind( ) )
        {
            return;
        }

        var mouseContact = _contact is SeatContact.Mouse;
        Mouse.Rebind( _pinch.Pointer );
        Take( new( ContactStep.MouseLost ) );

        if ( _pinch.Pointer is null && _contact is not SeatContact.Finger && !HasTabletFocus )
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
        Mouse.Cursor.Name = name;
        RefreshCursors( );
    }

    /// <summary>
    /// Hides the pointer while a capture frame shows: a compositor that draws a software cursor puts it in its captures, where the
    /// eyedropper would sample the crosshair instead of the screen. A pen's cursor is hidden only where the compositor has cursor shapes, as
    /// the seat could not give it back otherwise. The request also applies to tools arriving during the capture and to replacement pointers.
    /// </summary>
    internal void HideCursor( bool hidden )
    {
        if ( Mouse.Cursor.Hidden == hidden )
        {
            return;
        }

        Mouse.Cursor.Hidden = hidden;
        RefreshCursors( );
    }

    internal void RefreshCursors( )
    {
        RefreshTabletCursors( );
        Mouse.RefreshCursor( );
    }

    /// <summary>Whether the mouse, a finger or a pen is over the overlay.</summary>
    internal bool IsPointingAtOverlay( ) =>
        Mouse.IsOverOverlay || FingerContact is not null || _tablet?.Tools.Any( tool => tool.IsOverOverlay ) == true;

    public void Dispose( )
    {
        _connection.SeatChanged -= Rebind;
        _pinch.Dispose( );
        _tablet?.Dispose( );
        Mouse.Dispose( );
        Keyboard.Dispose( );
        _wheelReplay?.Dispose( );
    }
}
