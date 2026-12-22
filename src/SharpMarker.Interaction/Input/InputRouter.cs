using System.Buffers;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Input;

public sealed partial class InputRouter
{
    private readonly SurfaceStack _stack;

    private ISurface? _capture;

    private PointerButtons _buttons;

    private bool _orphaned;

    private long _now;

    private ISurface? _hover;

    private long _focusEpoch;

    private int _keyRoutingDepth;

    /// <summary>A surface dismissed itself and is routing this same key again to the surfaces below it.</summary>
    internal bool IsForwardingKey => _keyRoutingDepth > 1;

    private Outcome _removal = Outcome.Ignored;

    /// <summary>
    /// The outcome that sets each cursor shape, made once per shape and repaint: every pointer motion ends by setting one, and joining the
    /// motion's own outcome with the variant that repaints as it does makes nothing.
    /// </summary>
    private readonly Dictionary<(string Cursor, bool Repaint), Outcome> _cursors = [];

    /// <summary>More cursor shapes than any surface names; past it the table starts again, so made-up names cannot grow it.</summary>
    private const int CursorShapes = 64;

    public InputRouter( SurfaceStack stack )
    {
        _stack = stack;
        stack.Removed += Removed;
    }

    public KeyboardOwner ResolveKeyOwner( KeyEvent key )
    {
        var surface = _capture;
        var focus = 0L;
        var surfaces = _stack.Items;
        for ( var index = surfaces.Count - 1; index >= 0; index-- )
        {
            var item = surfaces[index];
            focus += item.KeyboardFocusVersion;
            if ( surface is null && (item.Traits.HasFlag( SurfaceTraits.AcceptsKeys ) && item.WantsKey( key ) || item.Traits.HasFlag( SurfaceTraits.Modal )) )
            {
                surface = item;
            }
        }

        return new( surface?.Id, _stack.Version, _focusEpoch, focus );
    }

    public SurfaceId? Captured => _capture?.Id;

    private static bool IsCanvasOwner( SurfaceId owner ) => owner.Value == SurfaceNames.Canvas;

    /// <summary>A pointer button is down: the canvas or a surface is in the middle of a press, such as a stroke or a toolbar drag.</summary>
    public bool ButtonsHeld => _buttons != PointerButtons.None;

    public SurfaceId? PointerOwner { get; private set; }

    public bool AcceptsText => TextOwner( ) is not null;

    public TextInputSnapshot? TextInput
    {
        get
        {
            var owner = TextOwner( );
            var input = owner?.TextInput;
            if ( input is null || owner is null || owner.CoordinateScale == 1 && owner.Shift == default )
            {
                return input;
            }

            return input with { CursorRect = SurfaceCoordinates.Scale( input.CursorRect, owner.CoordinateScale ).Translate( owner.Shift ) };
        }
    }

    /// <summary>
    /// The topmost surface that takes text, unless a modal surface above it does not. Every input asks, for the input HUD, so it walks the
    /// stack in place rather than copying it.
    /// </summary>
    internal ISurface? TextOwner( )
    {
        var surfaces = _stack.Items;
        for ( var index = surfaces.Count - 1; index >= 0; index-- )
        {
            var traits = surfaces[index].Traits;
            if ( traits.HasFlag( SurfaceTraits.AcceptsText ) )
            {
                return surfaces[index];
            }

            if ( traits.HasFlag( SurfaceTraits.Modal ) )
            {
                return null;
            }
        }

        return null;
    }

    private void Removed( ISurface surface )
    {
        if ( ReferenceEquals( surface, _capture ) )
        {
            _removal = _removal.Combine( surface.Handle( new InteractionCanceled( _now, "Surface removed" ) ) );
            _capture = null;
            _orphaned = _buttons != PointerButtons.None;
        }
    }

    /// <summary>
    /// The table's first row: the topmost surface that guards an input takes it, before the overlay counts it as a press or a held key and
    /// before the capture or any surface sees it; null when none does. The tour card's Shift+Escape sits above a playback's guard. Every
    /// input asks, so the stack is walked in place.
    /// </summary>
    public Outcome? Guard( InputEvent input )
    {
        var surfaces = _stack.Items;
        for ( var index = surfaces.Count - 1; index >= 0; index-- )
        {
            if ( surfaces[index].Guard( input ) is { } taken )
            {
                return taken;
            }
        }

        return null;
    }

    public Outcome Route( InputEvent input )
    {
        _now = input.Timestamp;
        var outcome = Dispatch( input );
        var removed = _removal;
        _removal = Outcome.Ignored;

        return outcome.Combine( removed );
    }

    private Outcome Dispatch( InputEvent input )
    {
        if ( input is ViewGestureEvent gesture )
        {
            return RouteTouch( gesture, gesture.Owner );
        }

        if ( input is TouchTap tap )
        {
            return RouteTouch( tap, tap.Owner );
        }

        if ( input is FocusChanged { Gained: false } )
        {
            var canceled = CancelCapture( "Focus lost" );
            _buttons = PointerButtons.None;
            _orphaned = false;
            _focusEpoch++;
            canceled = canceled.Combine( LeaveHover( ) );

            return canceled.Combine( Broadcast( input ) );
        }

        if ( input is PointerLeft or PointerCanceled )
        {
            var canceled = CancelCapture( input is PointerLeft ? "Pointer left" : "Pointer canceled" );
            _buttons = PointerButtons.None;
            _orphaned = false;

            return canceled.Combine( LeaveHover( ) );
        }

        if ( input is PointerButton button )
        {
            if ( DropRetractedRelease( button ) )
            {
                return Outcome.Consumed;
            }

            var flag = Flag( button.Button );
            _buttons = button.Pressed ? _buttons | flag : _buttons & ~flag;
            if ( _orphaned )
            {
                _orphaned = _buttons != PointerButtons.None;

                return Outcome.Consumed;
            }

            var owner = _capture;
            var outcome = owner is null ? Pointer( button, button.Position, button.Button, button.Pressed ) : owner.Handle( Resting( owner, button ) );
            if ( _buttons == PointerButtons.None )
            {
                _capture = null;
            }

            return outcome;
        }

        if ( input is PointerMoved motion )
        {
            if ( _capture is not null )
            {
                var resting = ( PointerMoved ) Resting( _capture, motion );

                var handled = _capture.Handle( resting );

                return handled.Combine( CursorOutcome( _capture.Cursor( resting.Position ), handled.RequestsFrame ) );
            }

            if ( _orphaned )
            {
                return Outcome.Consumed;
            }

            return Motion( motion );
        }

        if ( input is Scrolled scroll )
        {
            return _capture?.Handle( Resting( _capture, input ) ) ?? Pointer( input, scroll.Position, null, false );
        }

        if ( input is KeyEvent key )
        {
            return RouteKey( key );
        }

        if ( input is TextCommit or TextPreedit or TextSelectionChanged )
        {
            var surfaces = _stack.Items;
            for ( var index = surfaces.Count - 1; index >= 0; index-- )
            {
                var surface = surfaces[index];
                if ( surface.Traits.HasFlag( SurfaceTraits.AcceptsText ) )
                {
                    return surface.Handle( input );
                }

                if ( surface.Traits.HasFlag( SurfaceTraits.Modal ) )
                {
                    return Outcome.Consumed;
                }
            }

            return Outcome.Ignored;
        }

        return Broadcast( input );
    }

    /// <summary>
    /// Hands an input such as a tick to every surface, in the order the stack had when it began, though a surface may open or close others as
    /// it handles it. The order is copied into a pooled array, so the ticks of an animation copy nothing.
    /// </summary>
    private Outcome Broadcast( InputEvent input )
    {
        var items = _stack.Items;
        var count = items.Count;
        var snapshot = ArrayPool<ISurface>.Shared.Rent( count );
        try
        {
            items.CopyTo( snapshot );
            var combined = Outcome.Ignored;
            for ( var index = 0; index < count; index++ )
            {
                combined = combined.Combine( snapshot[index].Handle( input ) );
            }

            return combined;
        }
        finally
        {
            ArrayPool<ISurface>.Shared.Return( snapshot, clearArray: true );
        }
    }

    private Outcome RouteKey( KeyEvent key )
    {
        _keyRoutingDepth++;
        try
        {
            return DispatchKey( key );
        }
        finally
        {
            _keyRoutingDepth--;
        }
    }

    private Outcome DispatchKey( KeyEvent key )
    {
        if ( _capture is not null )
        {
            var captured = _capture.Handle( key );
            if ( captured.Handled )
            {
                return captured;
            }
        }

        foreach ( var surface in _stack
                     .Items.Reverse( )
                     .ToArray( ) )
        {
            if ( !ReferenceEquals( surface, _capture ) && surface.Traits.HasFlag( SurfaceTraits.AcceptsKeys ) && surface.WantsKey( key ) )
            {
                var result = surface.Handle( key );
                if ( result.Handled )
                {
                    return result;
                }

                return surface.Traits.HasFlag( SurfaceTraits.Modal ) && !surface.AllowsShortcuts( key )
                    ? Outcome.Consumed
                    : result.Combine( Shortcuts?.Invoke( key ) ?? Outcome.Ignored );
            }

            if ( surface.Traits.HasFlag( SurfaceTraits.Modal ) )
            {
                return ReferenceEquals( surface, _capture ) && surface.AllowsShortcuts( key ) ? Shortcuts?.Invoke( key ) ?? Outcome.Ignored : Outcome.Consumed;
            }
        }

        return Shortcuts?.Invoke( key ) ?? Outcome.Ignored;
    }

    private Outcome Pointer( InputEvent input, Point2 point, MouseButton? button, bool press, bool afterDismissal = false )
    {
        foreach ( var surface in _stack
                     .PointerItems.Reverse( )
                     .ToArray( ) )
        {
            if ( !surface.Traits.HasFlag( SurfaceTraits.HitTransparent ) )
            {
                var mods = input is PointerButton pressInput ? pressInput.Mods : Modifiers.None;
                var claim = surface.ClaimPointer( SurfaceCoordinates.Local( surface, point ), button, mods );
                if ( claim != Claim.None )
                {
                    PointerOwner = surface.Id;
                    if ( afterDismissal && surface.Traits.HasFlag( SurfaceTraits.Chrome ) )
                    {
                        return Outcome.Consumed;
                    }

                    if ( claim == Claim.Capture && press )
                    {
                        _capture = surface;
                    }

                    return surface.Handle( Resting( surface, input ) );
                }
            }

            if ( surface.Traits.HasFlag( SurfaceTraits.Modal ) )
            {
                if ( press && surface.Traits.HasFlag( SurfaceTraits.DismissOnOutsidePress ) )
                {
                    var dismissed = surface.Handle( new InteractionCanceled( _now, InteractionCanceled.OutsidePress ) );
                    _stack.Remove( surface.Id );
                    if ( button == MouseButton.Right && surface.Traits.HasFlag( SurfaceTraits.Context ) )
                    {
                        // A secondary press asks for the context under the pointer, so it continues below the dismissed surface.
                        return dismissed
                            .Combine( Pointer( input, point, button, press, afterDismissal: true ) )
                            .Combine( Outcome.Consumed );
                    }

                    return dismissed.Combine( Outcome.Consumed );
                }

                return Outcome.Consumed;
            }
        }

        return Outcome.Ignored;
    }

    internal SurfaceId? SurfaceAt( Point2 point ) => PointerTarget( point ).Hovered?.Id;

    private (ISurface? Hovered, bool Modal) PointerTarget( Point2 point )
    {
        ISurface? hovered = null;
        var modal = false;
        var surfaces = _stack.PointerItems;
        for ( var index = surfaces.Count - 1; index >= 0; index-- )
        {
            var surface = surfaces[index];
            if ( hovered is null && surface.Contains( SurfaceCoordinates.Local( surface, point ) ) &&
                 !surface.Traits.HasFlag( SurfaceTraits.HitTransparent ) )
            {
                hovered = surface;
            }

            if ( surface.Traits.HasFlag( SurfaceTraits.Modal ) )
            {
                modal = true;

                break;
            }
        }


        return (hovered, modal);
    }

    private Outcome Motion( PointerMoved input )
    {
        var (hovered, modal) = PointerTarget( input.Position );
        var surfaces = _stack.PointerItems;
        PointerOwner = _capture?.Id ?? hovered?.Id;
        var outcome = ReferenceEquals( _hover, hovered ) ? Outcome.Ignored : LeaveHover( ).Combine( Outcome.Consumed );
        _hover = hovered;
        outcome = outcome.Combine( hovered is null ? Outcome.Ignored : hovered.Handle( Resting( hovered, input ) ) );
        var canvas = surfaces.Count > 0 && surfaces[0].Id.Value == SurfaceNames.Canvas ? surfaces[0] : null;
        if ( !modal && canvas is not null && !ReferenceEquals( canvas, hovered ) )
        {
            outcome = outcome.Combine( canvas.Handle( input ) );
        }

        var cursor = hovered is null ? "default" : hovered.Cursor( SurfaceCoordinates.Local( hovered, input.Position ) );

        return outcome.Combine( CursorOutcome( cursor, outcome.RequestsFrame ) );
    }

    private Outcome CursorOutcome( string cursor, bool repaint )
    {
        if ( _cursors.TryGetValue( (cursor, repaint), out var outcome ) )
        {
            return outcome;
        }

        if ( _cursors.Count >= 2 * CursorShapes )
        {
            _cursors.Clear( );
        }

        outcome = new( true, [new SetCursor( cursor )] ) { RequestsFrame = repaint };
        _cursors.Add( (cursor, repaint), outcome );

        return outcome;
    }

    private Outcome LeaveHover( )
    {
        var previous = _hover;
        _hover = null;

        return previous?.Handle( new PointerLeft( _now ) ) ?? Outcome.Ignored;
    }

    /// <summary>Ends the pointer's capture without its release. A capture may show its press, as a held button does, so it asks for a frame.</summary>
    public Outcome CancelCapture( string reason )
    {
        var surface = _capture;
        _capture = null;
        _orphaned = _buttons != PointerButtons.None;

        return surface
                   ?.Handle( new InteractionCanceled( _now, reason ) )
                   .Combine( Outcome.Consumed ) ??
               Outcome.Ignored;
    }

    private static PointerButtons Flag( MouseButton button ) => ( PointerButtons ) (1 << ( int ) button);

    /// <summary>
    /// A pointer input in the surface's logical coordinates: remove its dodge shift, then divide by its layout scale.
    /// Claims, cursor queries and captured input all use this same conversion.
    /// </summary>
    private static InputEvent Resting( ISurface surface, InputEvent input )
    {
        if ( surface.Shift == default && surface.CoordinateScale == 1 )
        {
            return input;
        }

        return input switch
        {
            PointerMoved motion => motion with { Position = SurfaceCoordinates.Local( surface, motion.Position ) },
            PointerButton button => button with { Position = SurfaceCoordinates.Local( surface, button.Position ) },
            Scrolled scroll => scroll with { Position = SurfaceCoordinates.Local( surface, scroll.Position ) },
            _ => input
        };
    }
}

public readonly record struct KeyboardOwner( SurfaceId? Surface, long StackVersion, long FocusEpoch, long FocusVersion );
