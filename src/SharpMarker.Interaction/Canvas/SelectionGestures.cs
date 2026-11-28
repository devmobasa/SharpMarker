using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using DomainTokens = global::SharpMarker.Domain;
using DrawingHandleNames = SharpMarker.Interaction.Names.DrawingHandleNames;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Canvas;

/// <summary>
/// The select tool's press policy, which an Alt+click with any tool uses too, and the selection handles it hit-tests. A handle starts a
/// resize, rotation or bend, and Alt on a vertex removes it; empty canvas starts a marquee; a second click on an object opens it; Shift
/// toggles the object; a selected object starts a move. It owns the handle cache, the selection frame, the pending double click and the
/// cursor a resize keeps. The canvas owns the active gesture.
/// </summary>
internal sealed partial class SelectionGestures( ISelectionGesturesContext app )
{
    private ISelectionGesturesContext State => app;

    /// <summary>The cursor of the pressed handle, kept while its resize runs.</summary>
    internal string ResizeCursor { get; private set; } = "default";

    /// <summary>Starts the gesture a select-tool press begins in the canvas's gesture slot, if any.</summary>
    internal Outcome Press( PointerButton input, Point2 point, ref IEditSession? gesture )
    {
        // Every press settles the last click: this one pairs with it as a double click, or parts them.
        var first = FirstClickOf( input );
        _clicks.Forget( );
        _press = null;
        var handle = SelectionHandles.Hit( Handles( null ), input.Position );
        if ( handle is not null )
        {
            return PressHandle( input, handle, first, ref gesture );
        }

        var hit = TopShapeAt( point );
        var shift = input.Mods.HasFlag( Modifiers.Shift );
        if ( hit is null )
        {
            gesture = new MarqueeSession( app, point, shift );
            if ( !shift )
            {
                app.Select( [] );
            }

            return Outcome.Consumed;
        }

        // The second press of a double click leaves the selection as the first click made it, so a drag still moves all of it; it holds
        // still within the click radius, and its release opens the object.
        var second = first == hit.Id;
        _press = new( hit.Id, input.Position, input.Timestamp, second, shift );
        if ( !second )
        {
            SelectOnPress( hit, shift );
        }

        if ( State.Selection.Contains( hit.Id ) )
        {
            gesture = new MoveSession( app, point, second ? DoubleClickPixels : 0 );
        }

        return Outcome.Consumed;
    }

    /// <summary>
    /// A handle starts its resize, rotation or bend, and Alt on a vertex removes it. When the first click on an object revealed the handle
    /// under the pointer, the press is the second click of a double click on that object: it holds still within the click radius, so a still
    /// release opens the object and a drag resizes, turns or bends as ever.
    /// </summary>
    private Outcome PressHandle( PointerButton input, SelectionHandle handle, ShapeId? first, ref IEditSession? gesture )
    {
        ShapeId? second = first is { } clicked && State.Selection.Contains( clicked ) ? clicked : null;
        if ( second is null && TryRemovePolygonVertex( handle, input.Mods ) is { } removed )
        {
            return removed;
        }

        var hold = second is null ? 0 : DoubleClickPixels;
        ResizeCursor = Cursor( input.Position );
        gesture = handle.Id.Value == DrawingHandleNames.Rotate
            ? new RotateSession( app, input.Position, hold )
            : new ResizeSession( app, handle, input.Position, hold );

        // A press on a bend handle bends the arrow to it at once, unless the press holds still.
        if ( handle.Id.Value == DomainTokens.DrawingHandleNames.Bend )
        {
            gesture.Update( new PointerMoved( input.Timestamp, input.Position, PointerButtons.Left, input.Mods ) );
        }

        if ( second is { } id )
        {
            _press = new( id, input.Position, input.Timestamp, true, input.Mods.HasFlag( Modifiers.Shift ) );
        }

        return Outcome.Consumed;
    }

    /// <summary>The topmost object under a scene point, searched back to front without copying the scene.</summary>
    internal Shape? TopShapeAt( Point2 point )
    {
        var shapes = State.Scene.Shapes;
        for ( var index = shapes.Length - 1; index >= 0; index-- )
        {
            if ( State.Kinds.WorldHitTest( shapes[index], point, State.HitTolerance / State.Viewport.Zoom, State.ShapeContext ) )
            {
                return shapes[index];
            }
        }

        return null;
    }

    /// <summary>The idle select tool's cursor: a handle's resize direction, a move over the selected object, or the default.</summary>
    internal string Cursor( Point2 point )
    {
        var handles = Handles( null );
        var hit = SelectionHandles.Hit( handles, point );
        var minX = float.PositiveInfinity;
        var minY = float.PositiveInfinity;
        var maxX = float.NegativeInfinity;
        var maxY = float.NegativeInfinity;
        for ( var index = 0; index < handles.Count; index++ )
        {
            var handle = handles[index];
            if ( handle.Id.Value != DrawingHandleNames.Rotate )
            {
                minX = MathF.Min( minX, handle.ScreenPoint.X );
                minY = MathF.Min( minY, handle.ScreenPoint.Y );
                maxX = MathF.Max( maxX, handle.ScreenPoint.X );
                maxY = MathF.Max( maxY, handle.ScreenPoint.Y );
            }
        }

        if ( hit is not null )
        {
            if ( hit.Id.Value.StartsWith( DomainTokens.ProtocolNames.Vertex, StringComparison.Ordinal ) )
            {
                return "crosshair";
            }

            if ( hit.Id.Value is DrawingHandleNames.Rotate or DomainTokens.DrawingHandleNames.Bend )
            {
                return "grab";
            }

            var direction = hit.ScreenPoint - new Point2( (minX + maxX) / 2, (minY + maxY) / 2 );
            var quadrant = (( int ) MathF.Round( MathF.Atan2( direction.Y, direction.X ) / (MathF.PI / 4) ) + 8) % 4;

            return quadrant switch
            {
                0 => ProtocolNames.EwResize,
                1 => ProtocolNames.NwseResize,
                2 => ProtocolNames.NsResize,
                _ => ProtocolNames.NeswResize
            };
        }

        return State.PrimaryShape is { } selected &&
               State
                   .Kinds.WorldBounds( selected, State.ShapeContext )
                   .Contains( State.Viewport.ToScene( point ) )
            ? "move"
            : "default";
    }

    private Outcome? TryRemovePolygonVertex( SelectionHandle handle, Modifiers mods )
    {
        if ( !mods.HasFlag( Modifiers.Alt ) ||
             !handle.Id.Value.StartsWith( DomainTokens.ProtocolNames.Vertex, StringComparison.Ordinal ) ||
             State.Selection.Length != 1 ||
             State.PrimaryShape is not { } shape )
        {
            return null;
        }

        var changed = State
            .Kinds.For( shape )
            .RemoveHandle( shape, handle.Id, State.ShapeContext );

        return app.Apply( SceneEdits.Replace( State.Scene, [changed] ), "Remove vertex" );
    }
}
