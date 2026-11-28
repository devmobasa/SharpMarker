using System.Collections.Frozen;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using DomainTokens = global::SharpMarker.Domain;
using DrawingHandleNames = SharpMarker.Interaction.Names.DrawingHandleNames;

namespace SharpMarker.Interaction.Canvas;

internal sealed class MarqueeSession : SceneGesture<IMarqueeContext>
{
    private readonly Point2 _start;

    private readonly bool _add;

    private readonly ShapeId[] _beforeSelection;

    private readonly SpatialCandidates _index;

    private Rect2 _box;

    private bool _moved;

    internal MarqueeSession( IMarqueeContext app, Point2 start, bool add ) : base( app )
    {
        _start = start;
        _add = add;
        _beforeSelection = app.Selection.ToArray( );
        _box = Rect2.FromPoints( start, start );
        _index = new( Before, State.Kinds, State.ShapeContext );
    }

    public override string Label => "Marquee";

    public override Outcome Update( InputEvent input )
    {
        if ( Position( input ) is { } point )
        {
            var scenePoint = State.Viewport.ToScene( point );
            _moved |= (scenePoint - _start).Length * State.Viewport.Zoom >= 4;
            _box = Rect2.FromPoints( _start, scenePoint );
        }

        return Outcome.Consumed;
    }

    public override EditResult<Scene>? Commit( )
    {
        if ( _moved )
        {
            var hits = _index
                .Query( _box )
                .Where( index => State.Kinds.WorldIntersects( Before.Shapes[index], _box, State.ShapeContext ) )
                .Select( index => Before.Shapes[index].Id );

            App.Select( _add ? _beforeSelection.Concat( hits ) : hits );
        }

        return null;
    }

    public override void Cancel( )
    {
        base.Cancel( );
        App.Select( _beforeSelection );
    }

    public override void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( _moved )
        {
            builder.Add( new( new( NodeLayer.Live, NodeOwners.Marquee, 0 ), State.Viewport.ToScreen( _box ), NodeSpace.Screen,
                new WidgetVisual( WidgetKinds.Marquee, "" ) ) );
        }
    }
}

public sealed record SelectionHandle( HandleId Id, Point2 ScreenPoint, ResizeAnchor Anchor, bool KindHandle = false );

internal static class SelectionHandles
{
    internal static IReadOnlyList<SelectionHandle> For( ISelectionHandlesContext state, bool resolvePreview = true )
    {
        var index = state.Index;
        var selected = state
            .Selection.Select( id => index.TryGet( id, out var shape ) ? resolvePreview ? state.ResolveShape( shape! ) : shape : null )
            .OfType<Shape>( )
            .ToArray( );

        var frame = SelectionFrame.For( selected, state.Kinds, state.ShapeContext );
        if ( frame is null )
        {
            return [];
        }

        Point2 Screen( Point2 point ) => state.Viewport.ToScreen( frame.ToWorld.Transform( point ) );

        IReadOnlyList<SelectionHandle> result = BoxHandles( frame.Bounds, Screen );
        if ( selected.Length == 1 )
        {
            var shape = selected[0];
            var kind = state.Kinds.For( shape );
            var local = kind.LocalBounds( shape, state.ShapeContext );
            var handles = kind.Handles( shape, state.ShapeContext );
            if ( handles.Count > 0 )
            {
                var specific = handles
                    .Select( handle => new SelectionHandle( handle.Id, state.Viewport.ToScreen( shape
                        .Placement.Transform( local )
                        .Transform( handle.Position ) ), ResizeAnchor.Center, true ) )
                    .ToArray( );

                result = kind.Capabilities.HasFlag( ShapeCapabilities.Vertices ) ? [.. specific, .. result] : specific;
            }
        }

        if ( selected.Any( shape => state
                .Kinds.For( shape )
                .Capabilities.HasFlag( ShapeCapabilities.Rotate ) ) )
        {
            var top = new Point2( frame.Bounds.Center.X, frame.Bounds.Top - 24 / state.Viewport.Zoom );
            result = [new( new( DrawingHandleNames.Rotate ), Screen( top ), ResizeAnchor.Center ), .. result];
        }

        return result;
    }

    internal static IReadOnlyList<SelectionHandle> ForBounds( Rect2 box, Viewport viewport, Affine2? axesToWorld = null, bool rotate = false )
    {
        Point2 Screen( Point2 point ) => viewport.ToScreen( (axesToWorld ?? Affine2.Identity).Transform( point ) );

        var handles = BoxHandles( box, Screen );

        return !rotate
            ? handles
            : [new( new( DrawingHandleNames.Rotate ), Screen( new( box.Center.X, box.Top - 24 / viewport.Zoom ) ), ResizeAnchor.Center ), .. handles];
    }

    internal static SelectionHandle? Hit( IReadOnlyList<SelectionHandle> handles, Point2 point ) => handles.FirstOrDefault( handle =>
        MathF.Abs( handle.ScreenPoint.X - point.X ) <= 6 && MathF.Abs( handle.ScreenPoint.Y - point.Y ) <= 6 );

    private static IReadOnlyList<SelectionHandle> BoxHandles( Rect2 box, Func<Point2, Point2> screen ) =>
    [
        new( new( DrawingHandleNames.Nw ), screen( new( box.Left, box.Top ) ), ResizeAnchor.BottomRight ),
        new( new( DrawingHandleNames.Ne ), screen( new( box.Right, box.Top ) ), ResizeAnchor.BottomLeft ),
        new( new( DrawingHandleNames.Se ), screen( new( box.Right, box.Bottom ) ), ResizeAnchor.TopLeft ),
        new( new( DrawingHandleNames.Sw ), screen( new( box.Left, box.Bottom ) ), ResizeAnchor.TopRight ),
        new( new( DrawingHandleNames.N ), screen( new( box.Center.X, box.Top ) ), ResizeAnchor.Bottom ),
        new( new( DrawingHandleNames.E ), screen( new( box.Right, box.Center.Y ) ), ResizeAnchor.Left ),
        new( new( DrawingHandleNames.S ), screen( new( box.Center.X, box.Bottom ) ), ResizeAnchor.Top ),
        new( new( DrawingHandleNames.W ), screen( new( box.Left, box.Center.Y ) ), ResizeAnchor.Right )
    ];
}
