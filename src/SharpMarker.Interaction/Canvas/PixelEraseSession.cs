using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

/// <summary>
/// Screen-space outline of the pixel-eraser brush while it hovers or drags over the canvas: a ring of <see cref="Radius"/>, or for the
/// rectangle brush an upright square of that half side.
/// </summary>
public sealed record EraserBrushVisual( Point2 Center, float Radius, EraserShape Shape = EraserShape.Round );

/// <summary>The eraser keeps its own width; the pixel brush radius is half of it, in scene units like every stroke width.</summary>
internal static class EraserBrush
{
    internal static float Radius( ToolSettings tools ) => tools.StyleFor( Tool.Eraser )
                                                              .Width /
                                                          2;

    /// <summary>The style whose width the toolbar slider, wheel and thickness keys adjust while <paramref name="current"/> is active.</summary>
    internal static Tool WidthOwner( Tool current ) => current == Tool.Eraser ? Tool.Eraser : Tool.Pen;

    /// <summary>A default width edit changes the eraser alone, or every drawing tool except the eraser.</summary>
    internal static bool SharesWidth( Tool tool, Tool current ) => (tool == Tool.Eraser) == (current == Tool.Eraser);
}

/// <summary>
/// Pixel eraser: removes only the freehand ink under the swept brush, round or Wayscriber's rectangle, and splits strokes where they are
/// cut. One immutable <see cref="StrokeEraseVisual"/> is painted live and committed as a single history step. Per-motion work is a spatial
/// query plus the touched strokes; it never scans the scene.
/// </summary>
internal sealed class PixelEraseSession : SceneGesture<IPixelEraseContext>
{
    private readonly float _radius;

    private readonly EraserShape _shape;

    private readonly SpatialCandidates _index;

    private readonly List<Shape> _scratch = [];

    private Point2 _previous;

    private StrokeEraseVisual _visual = StrokeEraseVisual.Empty;

    internal PixelEraseSession( IPixelEraseContext app, Point2 start ) : base( app )
    {
        _previous = start;
        _radius = EraserBrush.Radius( app.Session.Tools );
        _shape = State.EraserShape;
        var blocked = Before
            .Shapes.Where( shape => shape is { Locked: true, Group: not null } )
            .Select( shape => shape.Group )
            .ToHashSet( );

        _index = new( Before, State.Kinds, State.ShapeContext, shape => StrokeErasing.CanErase( shape ) && !shape.Locked && !blocked.Contains( shape.Group ),
            painted: true );

        State.TakePreview( this, new( Before, shape => _visual.Resolve( shape ), visual: ( ) => _visual, snapshot: Snapshot ) );
    }

    public override string Label => "Erase ink";

    public override Outcome Update( InputEvent input )
    {
        if ( Position( input ) is not { } screen )
        {
            return Outcome.Consumed;
        }

        var point = State.Viewport.ToScene( screen );
        var sweep = new EraserSweep( _previous, point, _radius, _shape );
        var pieces = _visual.Pieces;
        var candidates = _index.Query( Rect2
            .FromPoints( _previous, point )
            .Inflate( _radius ) );

        for ( var candidate = 0; candidate < candidates.Count; candidate++ )
        {
            var original = Before.Shapes[candidates[candidate]];
            if ( Cut( pieces, original, sweep ) is not { } remaining )
            {
                continue;
            }

            pieces = pieces.SetItem( original.Id, remaining );
            if ( remaining.IsEmpty )
            {
                _index.Remove( candidates[candidate] );
            }
        }

        if ( pieces != _visual.Pieces )
        {
            _visual = new( pieces );
        }

        _previous = point;

        return Outcome.Consumed;
    }

    public override EditResult<Scene>? Commit( ) => _visual.Pieces.IsEmpty ? null : _visual.Apply( Before );

    private ImmutableArray<Shape>? Cut( ImmutableDictionary<ShapeId, ImmutableArray<Shape>> pieces, Shape original, EraserSweep sweep )
    {
        if ( !pieces.TryGetValue( original.Id, out var current ) )
        {
            return StrokeErasing.Cut( original, sweep );
        }

        _scratch.Clear( );
        var changed = false;
        foreach ( var piece in current )
        {
            if ( StrokeErasing.Cut( piece, sweep ) is { } cut )
            {
                changed = true;
                _scratch.AddRange( cut );
            }
            else
            {
                _scratch.Add( piece );
            }
        }

        return changed ? [.. _scratch] : null;
    }

    private Scene Snapshot( )
    {
        var result = _visual.Pieces.IsEmpty ? null : _visual.Apply( Before );

        return result is { Success: true } ? result.Value : Before;
    }
}
