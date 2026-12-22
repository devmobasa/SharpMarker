using global::Wayland;
using global::Wayland.SourceGenerator;
using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

/// <summary>Translates protocol input on the owner thread. The router alone decides surface precedence.</summary>
internal sealed partial class SeatInput : IDisposable, WlTouch.IEvents
{
    private readonly WaylandConnection _connection;

    private OverlaySurface _surface;

    private readonly Action<InputEvent> _dispatch;

    private readonly TimeProvider _time;

    private readonly SeatPinch _pinch;

    private WlTouch? _touch;

    /// <summary>
    /// Which device owns the gesture: the mouse with its held buttons, the one finger that acts as the left button, as in Wayscriber, or one
    /// pen's tip. A pen tip may take over a finger; the others are ignored until it ends, so a mouse's motion never runs into a finger's
    /// stroke. <see cref="Take"/> is its only writer.
    /// </summary>
    private SeatContact _contact = SeatContact.Nobody.Now;

    internal SeatInput( WaylandConnection connection, OverlaySurface surface, Action<InputEvent> dispatch, Func<KeyEvent, KeyboardOwner> owner,
        TimeProvider time, ILogger logger )
    {
        _connection = connection;
        _surface = surface;
        _dispatch = dispatch;
        _time = time;
        Mouse = new( this, connection, dispatch, time );
        Fingers = new( this, connection.FingerDrawing, time, dispatch );
        Keyboard = new( connection, surface, dispatch, owner, IsPointingAtOverlay, time, logger );
        _pinch = new( connection, dispatch, time ) { Locate = LocatePinch };
        connection.SeatChanged += Rebind;
        connection.EnableInput( );
        Rebind( );
    }

    internal SeatKeyboard Keyboard { get; }

    internal SeatMouse Mouse { get; }

    internal SeatTouch Fingers { get; }

    private long Now => _time.GetTimestamp( );

    internal Modifiers Mods => Keyboard.Mods;

    /// <summary>A finger or a pen's tip owns the gesture, so the mouse's presses, motion and scrolling go nowhere.</summary>
    internal bool HasFingerOrPen => _contact is SeatContact.Finger or SeatContact.Pen;

    /// <summary>The place the held mouse press fixed for its stroke; null when the mouse holds no button or no place was fixed.</summary>
    internal Vector2? PressPlace => _contact is SeatContact.Mouse mouse ? mouse.PressPlace : null;

    /// <summary>A mouse button is down, so the pointer's surface keeps the motion until it is released.</summary>
    internal bool PointerHeld => _contact is SeatContact.Mouse;

    /// <summary>The mouse buttons the gesture holds.</summary>
    internal PointerButtons Held => _contact.Held;

    internal bool AcceptsInput => _surface.AcceptsInput;

    /// <summary>The contact's one writer.</summary>
    internal void Take( ContactChange change ) => _contact = _contact.After( change );
}
