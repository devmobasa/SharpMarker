using global::Wayland;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

internal sealed partial class SeatInput
{
    private WlSeat? _tabletSeat;

    private TabletSeat? _tablet;

    private Point2? _lastPosition;

    private long _hoverSequence;

    internal bool HasContact => _contact is not SeatContact.Nobody;

    /// <summary>Whether the tip of <paramref name="tool"/> owns the gesture.</summary>
    private bool IsPen( TabletTool tool ) => _contact is SeatContact.Pen pen && pen.Tool == tool;

    internal bool HasTabletFocus => _tablet?.Tools.Any( tool => tool.Near ) == true;

    /// <summary>Tablet children belong to one seat; replacing it first retires its contacts and proximity holders.</summary>
    private void RebindTablet( )
    {
        if ( IsTabletBindingCurrent( ) )
        {
            return;
        }

        _tablet?.Dispose( );
        _tablet = null;
        _tabletSeat = _connection.Seat;
        if ( _tabletSeat is not null && _connection.Tablets is { } manager )
        {
            _tablet = new TabletSeat( manager.GetTabletSeat( _tabletSeat ), this );
        }
    }

    private bool IsTabletBindingCurrent( ) => _tabletSeat == _connection.Seat &&
                                              (_tablet is not null || _connection.Tablets is null || _connection.Seat is null);

    private void RefreshTabletCursors( )
    {
        if ( _tablet is null )
        {
            return;
        }

        foreach ( var tool in _tablet.Tools )
        {
            tool.RefreshCursor( );
        }
    }

    /// <summary>Proximity is independent of tip contact, so an eraser end can select its tool while hovering.</summary>
    private void TabletEntered( TabletTool tool )
    {
        if ( !HasContact )
        {
            _dispatch( new FocusChanged( Now, false, true, true ) );
        }

        _dispatch( new StylusProximity( Now, tool.Identity, true, tool.IsEraser ) );
    }

    /// <summary>Only the contact owner draws. A pressure change at a stationary tip is still a new sample.</summary>
    private void TabletSample( TabletTool tool, bool moved, bool pressureChanged )
    {
        if ( !tool.Near || !tool.HasPosition )
        {
            return;
        }

        if ( IsPen( tool ) )
        {
            if ( moved || pressureChanged )
            {
                ContinueTabletContact( tool );
            }

            return;
        }

        if ( moved )
        {
            tool.HoverSequence = NextHover( );
            if ( !HasContact )
            {
                DispatchMotion( tool.Position, PointerButtons.None, tool.Pressure );
            }
        }
    }

    /// <summary>
    /// The pen draws on, unless it crossed onto a monitor that shows another page: its stroke then ends at the edge with the pen's pressure,
    /// as a held mouse button's does, and the pen hovers until its tip lifts.
    /// </summary>
    private void ContinueTabletContact( TabletTool tool )
    {
        if ( PageEdgeBefore( tool.Position ) is not { } edge )
        {
            DispatchMotion( tool.Position, PointerButtons.Left, tool.Pressure, force: true );

            return;
        }

        DispatchMotion( edge, PointerButtons.Left, tool.Pressure, force: true );
        Take( new( ContactStep.PenEnded, Pen: tool ) );
        _dispatch( new PointerButton( Now, edge, MouseButton.Left, false, Mods ) { Pressure = tool.Pressure } );
        _surface.Input( );
        ReturnToHover( );
    }

    /// <summary>
    /// The first mouse, touch or tablet contact owns the gesture until its release or cancellation.
    /// A pen tip cancels a finger before taking its seat.
    /// Every admitted pen press quarantines the physical finger sequence, including ignored fingers after an owner or page-edge lift.
    /// </summary>
    private void TabletTip( TabletTool tool, bool pressed )
    {
        if ( pressed )
        {
            if ( !Fingers.TryAdmitPenTip( tool.Near, tool.HasPosition ) )
            {
                return;
            }

            CancelTouch( quarantine: true, reason: TouchCancelReason.PenTakeover );
            _surface.ResetKeyboardReclaim( );

            tool.AdmitHeldBarrels( );
            Mouse.FlushFrame( );
            DispatchMotion( tool.Position, PointerButtons.None, tool.Pressure );
            Take( new( ContactStep.PenDown, Pen: tool ) );
            _dispatch( new PointerButton( Now, tool.Position, MouseButton.Left, true, Mods ) { Pressure = tool.Pressure } );

            return;
        }

        if ( !IsPen( tool ) )
        {
            return;
        }

        Take( new( ContactStep.PenEnded, Pen: tool ) );
        _dispatch( new PointerButton( Now, tool.Position, MouseButton.Left, false, Mods ) { Pressure = tool.Pressure } );
        _surface.Input( );
        ReturnToHover( );
    }

    /// <summary>Barrels are source-identified shortcuts, not drawing contacts; another pen cannot release their holds.</summary>
    private bool TabletBarrel( TabletTool tool, uint button, bool pressed )
    {
        if ( !Fingers.TryAdmitStylusButton( tool.Near, tool.HasPosition, button, pressed, out var mapped ) )
        {
            return false;
        }

        if ( !HasContact )
        {
            DispatchMotion( tool.Position, PointerButtons.None, tool.Pressure );
        }

        _dispatch( new PointerButton( Now, tool.Position, mapped, pressed, Mods ) { Pressure = tool.Pressure, StylusTool = tool.Identity } );
        if ( !pressed )
        {
            _surface.Input( );
        }

        return true;
    }

    /// <summary>Missing releases cancel only this tool's contact. Other near tools retain their own holds.</summary>
    private void TabletLeft( TabletTool tool )
    {
        tool.ForgetBarrelAdmission( );
        if ( IsPen( tool ) )
        {
            Take( new( ContactStep.PenEnded, Pen: tool ) );
            _dispatch( new PointerCanceled( Now ) );
        }

        if ( tool.Near )
        {
            tool.Near = false;
            _dispatch( new StylusProximity( Now, tool.Identity, false, tool.IsEraser ) );
        }

        if ( !HasContact )
        {
            ReturnToHover( );
        }
    }

    /// <summary>Numbers the hovers of the mouse and the pens, so the last one takes over after a contact.</summary>
    internal long NextHover( ) => ++_hoverSequence;

    /// <summary>Suppress identical hover positions, but never suppress a contact's pressure-only update.</summary>
    internal void DispatchMotion( Point2 position, PointerButtons held, float? pressure = null, bool force = false )
    {
        if ( !force && _lastPosition == position )
        {
            return;
        }

        _lastPosition = position;
        _dispatch( new PointerMoved( Now, position, held, Mods ) { Pressure = pressure } );
    }

    /// <summary>After a contact, return to the most recently moved near device, or report a real pointer departure.</summary>
    internal void ReturnToHover( )
    {
        var tool = LastTabletHover( );
        if ( tool is not null && (!Mouse.IsEntered || tool.HoverSequence > Mouse.HoverSequence) )
        {
            DispatchMotion( tool.Position, PointerButtons.None, tool.Pressure );

            return;
        }

        if ( Mouse.IsEntered && _connection.Pointer is not null )
        {
            Mouse.Rest( );

            return;
        }

        _lastPosition = null;
        _dispatch( new PointerLeft( Now ) );
    }

    private TabletTool? LastTabletHover( ) => _tablet?.Tools
        .Where( tool => tool.Near && tool.HasPosition )
        .MaxBy( tool => tool.HoverSequence );
}
