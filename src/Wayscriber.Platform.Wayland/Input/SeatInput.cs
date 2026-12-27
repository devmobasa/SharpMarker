using global::Wayland;
using global::Wayland.SourceGenerator;
using Microsoft.Extensions.Logging;
using Wayscriber.Domain;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Runtime.Host;

namespace Wayscriber.Platform.Wayland;

/// <summary>Translates protocol input on the owner thread. The router alone decides surface precedence.</summary>
internal sealed partial class SeatInput : IDisposable, WlTouch.IEvents
{
    private readonly WaylandConnection _connection;

    private OverlaySurface _surface;

    private readonly Action<InputEvent> _dispatch;

    private readonly TimeProvider _time;

    private readonly SeatPinch _pinch;

    private readonly WheelReplay? _wheelReplay;

    private readonly Func<Point2, Modifiers, bool>? _shouldTakePlainWheel;

    private readonly Func<bool>? _canReplayWheelNow;

    private readonly Func<bool>? _passesThroughNow;

    private WlTouch? _touch;

    /// <summary>
    /// Which device owns the gesture: the mouse with its held buttons, the one finger that acts as the left button, as in Wayscriber, or one
    /// pen's tip. A pen tip may take over a finger; the others are ignored until it ends, so a mouse's motion never runs into a finger's
    /// stroke. <see cref="Take"/> is its only writer.
    /// </summary>
    private SeatContact _contact = SeatContact.Nobody.Now;

    internal static SeatInput Create( WaylandConnection connection, OverlaySurface surface, Action<InputEvent> dispatch, InteractionController controller,
        TimeProvider time, ILogger logger, PointerInjector? injector )
    {
        var wheelReplay = injector is not null ? new WheelReplay( injector, logger ) : null;
        try
        {
            return wheelReplay is not null
                ? new( connection, surface, dispatch, controller.Router.ResolveKeyOwner, time, logger, wheelReplay,
                    controller.ShouldTakePlainWheel, controller.CanReplayWheelNow, ( ) => controller.Passthrough || controller.InputArea is not null )
                : new( connection, surface, dispatch, controller.Router.ResolveKeyOwner, time, logger );
        }
        catch
        {
            wheelReplay?.Dispose( );

            throw;
        }
    }

    internal SeatInput( WaylandConnection connection, OverlaySurface surface, Action<InputEvent> dispatch, Func<KeyEvent, KeyboardOwner> owner,
        TimeProvider time, ILogger logger, WheelReplay? wheelReplay = null, Func<Point2, Modifiers, bool>? shouldTakePlainWheel = null,
        Func<bool>? canReplayWheelNow = null, Func<bool>? passesThroughNow = null )
    {
        _connection = connection;
        _surface = surface;
        _dispatch = dispatch;
        _time = time;
        _wheelReplay = wheelReplay;
        _shouldTakePlainWheel = shouldTakePlainWheel;
        _canReplayWheelNow = canReplayWheelNow;
        _passesThroughNow = passesThroughNow;
        Mouse = new( this, connection, dispatch, time, wheelReplay );
        Fingers = new( this, connection.FingerDrawing, time, dispatch );
        Keyboard = new( connection, surface, dispatch, owner, IsPointingAtOverlay, time, logger, wheelReplay );
        _pinch = new( connection, dispatch, time ) { Locate = LocatePinch };
        connection.SeatChanged += Rebind;
        connection.EnableInput( );
        Rebind( );
    }

    internal WaylandDisplay Display => _connection.Display;

    internal WlCompositor? Compositor => _connection.Compositor;

    internal WlSeat? Seat => _connection.Seat;

    internal bool ShouldTakePlainWheel( Point2 position, Modifiers mods ) => _shouldTakePlainWheel?.Invoke( position, mods ) == true;

    internal bool CanReplayWheelNow( ) => _canReplayWheelNow?.Invoke( ) == true;

    internal bool IsPassingThrough( WlSurface surface ) =>
        _passesThroughNow?.Invoke( ) == true || surface.Events is OverlaySurface overlay && overlay.InputArea is not null;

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
