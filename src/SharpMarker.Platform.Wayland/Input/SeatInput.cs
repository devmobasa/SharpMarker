using CursorShape;
using global::Wayland;
using global::Wayland.SourceGenerator;
using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using TextInputUnstable;

namespace SharpMarker.Platform.Wayland;

/// <summary>Translates protocol input on the owner thread. The router alone decides surface precedence.</summary>
internal sealed partial class SeatInput : IDisposable, WlPointer.IEvents, WlKeyboard.IEvents, WlTouch.IEvents
{
    private readonly WaylandConnection _connection;

    private OverlaySurface _surface;

    private readonly Action<InputEvent> _dispatch;

    private readonly Func<KeyEvent, KeyboardOwner> _owner;

    private readonly TimeProvider _time;

    private readonly ILogger _logger;

    private readonly KeyboardLayoutLoader _layout = new( );

    private readonly SeatPinch _pinch;

    private WlKeyboard? _keyboard;

    private WlTouch? _touch;

    /// <summary>
    /// Which device owns the gesture: the mouse with its held buttons, the one finger that acts as the left button, as in Wayscriber, or one
    /// pen's tip. A pen tip may take over a finger; the others are ignored until it ends, so a mouse's motion never runs into a finger's
    /// stroke. <see cref="Take"/> is its only writer.
    /// </summary>
    private SeatContact _contact = SeatContact.Nobody.Now;

    private readonly SeatTouch _fingers;

    /// <summary>Mouse buttons pressed during another device's contact: their presses went nowhere, so their releases go nowhere either.</summary>
    private PointerButtons _swallowed;

    private WpCursorShapeDeviceV1? _cursor;

    private ImeInput? _ime;

    private Rect2? _textRect;

    private string _surrounding = "";

    private bool _entered;

    private readonly DrawingKeyboardClaim _drawingKeyboard = new( );

    private Point2 _position;

    private bool _motion;

    private PointerButtons _shortcutButtons;

    private uint _enterSerial;

    private string _cursorName = "default";

    private string? _sentCursor;

    private bool _cursorHidden;

    private readonly SeatScroll _scroll;

    private int _rate;

    private int _delay;

    private (uint Evdev, KeyEvent Event, KeyboardOwner Owner)? _repeat;

    internal SeatInput( WaylandConnection connection, OverlaySurface surface, Action<InputEvent> dispatch, Func<KeyEvent, KeyboardOwner> owner,
        TimeProvider time, ILogger logger )
    {
        _connection = connection;
        _surface = surface;
        _dispatch = dispatch;
        _owner = owner;
        _time = time;
        _scroll = new( ( axis, steps, source ) => dispatch( new Scrolled( Now, _position, axis, steps, source, Mods ) ) );
        _fingers = new( this, connection.FingerDrawing, time, dispatch );
        _logger = logger;
        _pinch = new( connection, dispatch, time ) { Locate = LocatePinch };
        connection.SeatChanged += Rebind;
        connection.EnableInput( );
        Rebind( );
    }

    internal long? RepeatDeadline { get; private set; }

    private long Now => _time.GetTimestamp( );

    internal Modifiers Mods => _layout.Current?.Modifiers ?? Modifiers.None;

    private int _textCaret = -1;

    private int _textAnchor = -1;

    /// <summary>A finger or a pen's tip owns the gesture, so the mouse's presses, motion and scrolling go nowhere.</summary>
    private bool HasFingerOrPen => _contact is SeatContact.Finger or SeatContact.Pen;

    /// <summary>The place the held mouse press fixed for its stroke; null when the mouse holds no button or no place was fixed.</summary>
    private Vector2? PressPlace => _contact is SeatContact.Mouse mouse ? mouse.PressPlace : null;

    /// <summary>The contact's one writer.</summary>
    private void Take( ContactChange change ) => _contact = _contact.After( change );
}
