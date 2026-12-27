using global::Wayland;
using global::Wayland.SourceGenerator;
using Wayscriber.Domain;
using Wayscriber.Interaction.Input;

namespace Wayscriber.Platform.Wayland;

/// <summary>
/// The mouse: where its pointer is on the overlay, the motion not sent yet, its buttons, wheel and cursor. The seat decides whether the
/// mouse, a finger or a pen owns the gesture.
/// </summary>
internal sealed class SeatMouse : WlPointer.IEvents, IDisposable
{
    private readonly SeatInput _owner;

    private readonly Action<InputEvent> _dispatch;

    private readonly TimeProvider _time;

    private readonly SeatScroll _scroll;

    private readonly WheelReplay? _wheelReplay;

    /// <summary>The serial of the enter while the pointer is over the overlay, or null.</summary>
    private uint? _entered;

    /// <summary>The surface with pointer focus; motion carries none, so its coordinates are relative to this one.</summary>
    private WlSurface? _surface;

    /// <summary>Where the pointer is on <see cref="_surface"/>, before its place is added.</summary>
    private Point2 _local;

    private Point2 _position;

    private bool _motion;

    /// <summary>A leave from one of the overlay's surfaces, held until the events read with it are handled.</summary>
    private WlSurface? _leaving;

    /// <summary>Mouse buttons pressed during another device's contact: their presses went nowhere, so their releases go nowhere either.</summary>
    private PointerButtons _swallowed;

    private PointerButtons _shortcutButtons;

    internal SeatMouse( SeatInput owner, WaylandConnection connection, Action<InputEvent> dispatch, TimeProvider time, WheelReplay? wheelReplay = null )
    {
        _owner = owner;
        _dispatch = dispatch;
        _time = time;
        _wheelReplay = wheelReplay;
        if ( _wheelReplay is not null )
        {
            _wheelReplay.DeferredPointerLeave = LeaveFromReplay;
        }

        _scroll = new( ( axis, steps, source ) => dispatch( new Scrolled( Now, _position, axis, steps, source, owner.Mods ) ) );
        Cursor = new( connection );
    }

    internal SeatCursor Cursor { get; }

    /// <summary>The pointer is over the overlay.</summary>
    internal bool IsEntered => _entered is not null;

    /// <summary>The overlay's surface under the pointer, or null when the pointer is elsewhere.</summary>
    internal WlSurface? Surface => IsEntered ? _surface : null;

    /// <summary>Counts the pointer's moves and arrivals over the overlay, so a choice made without moving it can wait for it to move.</summary>
    internal long Motions { get; private set; }

    /// <summary>When the pointer last hovered, in the seat's order of hovers.</summary>
    internal long HoverSequence { get; private set; }

    /// <summary>A raw pointer leave takes effect immediately, even while its visual leave waits for a frame.</summary>
    internal bool IsOverOverlay => IsEntered && _leaving is null && _surface is { } surface && _owner.PlaceOf( surface ) is not null;

    private long Now => _time.GetTimestamp( );

    /// <summary>Where the pointer is while it is over <paramref name="surface"/>, or null.</summary>
    internal Point2? PositionOn( WlSurface surface ) => IsEntered && surface == _surface ? _position : null;

    /// <summary>Another pointer, or none, takes the place of the seat's last one; nothing it held or pointed at outlives it.</summary>
    internal void Rebind( WlPointer? pointer )
    {
        ForgetShortcuts( );
        _entered = null;
        _motion = false;
        _wheelReplay?.ResetPointer( );
        _swallowed = PointerButtons.None;
        if ( pointer is not null )
        {
            pointer.Events = this;
        }

        Cursor.Rebind( pointer );
    }

    /// <summary>Forgets everything about a retired surface without reporting it.</summary>
    internal void Reset( )
    {
        _entered = null;
        _surface = null;
        _leaving = null;
        _motion = false;
        _wheelReplay?.ResetPointer( );
        _shortcutButtons = PointerButtons.None;
        _swallowed = PointerButtons.None;
        Cursor.Forget( );
        _scroll.Clear( );
    }

    /// <summary>The toolbar moved to another of the overlay's surfaces: the position is given again relative to the new one.</summary>
    internal void PlaceAgain( )
    {
        if ( _surface is not null && IsEntered )
        {
            _position = _local + (_owner.PlaceOf( _surface ) ?? default);
            _motion = true;
        }
    }

    /// <summary>After another device's contact the pointer takes over where it rests.</summary>
    internal void Rest( )
    {
        _motion = false;
        _owner.DispatchMotion( _position, _owner.Held );
    }

    internal void RefreshCursor( ) => Cursor.Refresh( _entered, (_surface?.Events as OverlaySurface)?.Scale ?? 1 );

    public void OnEnter( uint serial, WlSurface surface, WlFixed x, WlFixed y )
    {
        if ( _wheelReplay?.TryTakeEchoPointerEnter( surface == _surface ) == true )
        {
            _entered = serial;
            Cursor.Forget( );
            RefreshCursor( );

            return;
        }

        var crossing = _leaving is not null;
        _leaving = null;
        var place = _owner.PlaceOf( surface );
        if ( place is not { } offset )
        {
            if ( crossing )
            {
                Leave( );
            }

            _entered = null;

            return;
        }

        _entered = serial;
        _surface = surface;
        Cursor.Forget( );
        _local = new( ( float ) ( double ) x, ( float ) ( double ) y );
        _position = _local + offset;
        Motions++;
        HoverSequence = _owner.NextHover( );
        _owner.RefreshCursors( );

        // Moving on from another of the overlay's monitors is no new arrival.
        if ( !crossing )
        {
            _dispatch( new FocusChanged( Now, false, true, true ) );
        }

        // Where the pointer rests is known from the enter, so it goes out as motion with the frame: a ruler or a hover that starts before
        // the pointer moves starts there.
        _motion = _owner.AcceptsInput;
    }

    /// <summary>
    /// Across several monitors a leave waits until the events read with it are handled: moving from one of the overlay's monitors to the
    /// next sends a leave and an enter together, and that is not leaving the overlay. On one monitor it is handled at once.
    /// </summary>
    public void OnLeave( uint serial, WlSurface surface )
    {
        if ( _owner.PlaceOf( surface ) is null || surface != _surface )
        {
            return;
        }

        _wheelReplay?.PointerLeft( );
        if ( _wheelReplay?.TryDeferPointerLeave( ) == true )
        {
            return;
        }

        if ( _owner.IsAcross )
        {
            _leaving = surface;

            return;
        }

        Leave( );
    }

    /// <summary>
    /// One of the overlay's surfaces is about to go with its monitor. No leave counts for a surface that is gone, so the pointer leaves it
    /// now, and a press held there ends.
    /// </summary>
    internal void SurfaceGone( WlSurface surface )
    {
        if ( surface != _surface )
        {
            return;
        }

        _leaving = null;
        _motion = false;
        _wheelReplay?.ResetPointer( );
        Leave( );
    }

    private void LeaveFromReplay( )
    {
        if ( _surface is null )
        {
            return;
        }

        Leave( );
    }

    private void Leave( )
    {
        // The pointer leaving takes nothing from a finger still down: its stroke goes on. Where the pointer was is forgotten, and so are
        // presses swallowed meanwhile, whose releases may now never come.
        _swallowed = PointerButtons.None;
        _surface = null;
        ForgetShortcuts( );
        if ( _owner.HasFingerOrPen )
        {
            _entered = null;
            _motion = false;

            return;
        }

        FlushFrame( );
        var mouseContact = _owner.PointerHeld;
        _entered = null;
        _owner.Take( new( ContactStep.MouseLost ) );
        if ( mouseContact && _owner.HasTabletFocus )
        {
            _dispatch( new PointerCanceled( Now ) );
        }

        _owner.ReturnToHover( );
    }

    public void OnMotion( uint time, WlFixed x, WlFixed y )
    {
        if ( _wheelReplay?.InBatch == true )
        {
            return;
        }

        // Followed while a finger is down too, and sent once it lifts.
        if ( !IsEntered || !_owner.AcceptsInput || _surface is null )
        {
            return;
        }

        // A held button keeps the motion on the surface it began on, past its edge, so the place stays that surface's.
        var local = new Point2( ( float ) ( double ) x, ( float ) ( double ) y );
        var position = local + (_owner.PressPlace ?? _owner.PlaceOf( _surface ) ?? default);
        EndPressAtPageEdge( position );
        _local = local;
        _position = position;
        Motions++;
        if ( !_owner.PointerHeld )
        {
            HoverSequence = _owner.NextHover( );
        }

        _motion = true;
    }

    public void OnButton( uint serial, uint time, uint button, WlPointer.ButtonStateEnum state )
    {
        _wheelReplay?.Button( button, state == WlPointer.ButtonStateEnum.Pressed );
        FlushFrame( );
        if ( !_owner.Fingers.TryAdmitMouseButton( IsEntered, button, state == WlPointer.ButtonStateEnum.Pressed, out var mapped ) )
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
        if ( _owner.HasFingerOrPen || !pressed && _swallowed.HasFlag( flag ) )
        {
            _swallowed = _owner.Fingers.RejectMouseButton( _swallowed, flag, pressed );

            return;
        }

        // A fresh press is the button's own again, whatever became of a swallowed one.
        _swallowed &= ~flag;

        // A press on another monitor that would open something, such as a text edit or a menu, or one made while something is open on the
        // toolbar's monitor, goes nowhere: the toolbar moves there first, closing what was open. Strokes act at once.
        if ( pressed && _surface is { } elsewhere && _owner.IsPressElsewhereRefused( elsewhere, mapped ) )
        {
            _swallowed = _owner.Fingers.RejectMouseButton( _swallowed, flag, pressed );
            _owner.NotePressElsewhere( elsewhere, touched: true );

            return;
        }

        _owner.DispatchMotion( _position, _owner.Held );
        _owner.Take( pressed ? new( ContactStep.MousePressed, flag, PlaceToFix( ) ) : new( ContactStep.MouseReleased, flag ) );

        _owner.NotePress( pressed );

        _dispatch( new PointerButton( Now, _position, mapped, pressed, _owner.Mods ) );
        if ( !pressed )
        {
            _owner.NoteRelease( );
            if ( !_owner.HasContact )
            {
                _owner.ReturnToHover( );
            }
        }
    }

    /// <summary>
    /// A side button is a shortcut, not a drawing button: it takes no part in the held flags, the swallowed presses or the touch
    /// arbitration, so it neither blocks a finger nor is dropped while one is down.
    /// </summary>
    private void SideButton( MouseButton button, bool pressed )
    {
        _owner.NotePress( pressed );

        var flag = EvdevButtons.Flag( button );
        _shortcutButtons = pressed ? _shortcutButtons | flag : _shortcutButtons & ~flag;
        _dispatch( new PointerButton( Now, _position, button, pressed, _owner.Mods ) );
        if ( !pressed )
        {
            _owner.NoteRelease( );
        }
    }

    /// <summary>
    /// The pointer leaving or the mouse going away takes its held side buttons' releases elsewhere. Their holds are reported lost, not
    /// released, so a held command ends without a tap or a choice; a tablet or touch contact that still owns input goes on.
    /// </summary>
    private void ForgetShortcuts( )
    {
        if ( _shortcutButtons == PointerButtons.None )
        {
            return;
        }

        _shortcutButtons = PointerButtons.None;
        _dispatch( new MouseShortcutsLost( Now ) );
    }

    private bool CanAcceptAxis => IsEntered && _owner.AcceptsInput && !_owner.HasFingerOrPen;

    private bool Axis( WlPointer.AxisEnum axis, float steps, int precision )
    {
        if ( _wheelReplay?.InBatch == true || !CanAcceptAxis )
        {
            return false;
        }

        _scroll.Add( axis, steps, precision );

        return true;
    }

    public void OnAxis( uint time, WlPointer.AxisEnum axis, WlFixed value )
    {
        if ( Axis( axis, ( float ) ( double ) value / 15, SeatScroll.ContinuousPrecision ) )
        {
            _wheelReplay?.RecordValue( time, axis, ( double ) value );
        }
    }

    public void OnAxisDiscrete( WlPointer.AxisEnum axis, int discrete )
    {
        if ( Axis( axis, discrete, SeatScroll.DiscretePrecision ) )
        {
            _wheelReplay?.RecordDiscrete( axis, discrete );
        }
    }

    public void OnAxisValue120( WlPointer.AxisEnum axis, int value120 )
    {
        if ( Axis( axis, value120 / 120f, SeatScroll.Value120Precision ) )
        {
            _wheelReplay?.RecordValue120( axis, value120 );
        }
    }

    public void OnAxisSource( WlPointer.AxisSourceEnum source )
    {
        if ( _wheelReplay?.TryHandleAxisSource( source, CanAcceptAxis ) == true )
        {
            return;
        }

        _scroll.Source = ( ScrollSource ) (( int ) source + 1);
    }

    public void OnAxisStop( uint time, WlPointer.AxisEnum axis )
    {
        if ( _wheelReplay?.TryHandleAxisStop( time, axis, CanAcceptAxis ) == true )
        {
            return;
        }

        FlushFrame( );
    }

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

    internal void FlushFrame( )
    {
        if ( _motion && !_owner.HasFingerOrPen )
        {
            _motion = false;
            _owner.DispatchMotion( _position, _owner.Held, force: _owner.PointerHeld );
        }

        if ( _wheelReplay?.TryHandlePending( _owner, _surface, _position, CanAcceptAxis, _scroll ) == true )
        {
            return;
        }

        _scroll.Flush( );
    }

    /// <summary>
    /// A stroke held from one page onto a monitor that shows another page ends at the edge, as if released there, so nothing is drawn on the
    /// first page beneath the second; it is drawn up to the edge first, however far the last sample was from it, and the real release then
    /// goes nowhere.
    /// </summary>
    private void EndPressAtPageEdge( Point2 next )
    {
        var left = EvdevButtons.Flag( MouseButton.Left );
        if ( !_owner.Held.HasFlag( left ) || _owner.PageEdge( _position, next ) is not { } edge )
        {
            return;
        }

        FlushFrame( );
        _owner.DispatchMotion( edge, _owner.Held );
        _owner.Take( new( ContactStep.MouseReleased, left ) );
        _swallowed |= left;
        _dispatch( new PointerButton( Now, edge, MouseButton.Left, false, _owner.Mods ) );
    }

    /// <summary>
    /// Where the surface under the pointer sits, which the first button down fixes for the rest of the stroke, so a layout change cannot mix
    /// two transforms; null on one monitor.
    /// </summary>
    private Vector2? PlaceToFix( ) => _owner.IsAcross && _surface is not null ? _owner.PlaceOf( _surface ) : null;

    public void Dispose( ) => Cursor.Dispose( );
}
