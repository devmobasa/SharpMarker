using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Interaction.Canvas;

public readonly record struct VisibleCaptureMark( int Number, Shape Shape, Rect2 Pixels, bool Clipped );

/// <summary>Numbers the marks that intersect the saved raster, in their original drawing order.</summary>
public static class CaptureMarkGeometry
{
    public static List<VisibleCaptureMark> Read( ImmutableArray<Shape> shapes, ImmutableArray<ShapeId> drawingOrder, ShapeKindRegistry kinds,
        ShapeContext context, Viewport view, Affine2 toPixels, Rect2 crop, CancellationToken stop = default )
    {
        var visible = new List<VisibleCaptureMark>( );
        var image = new Rect2( 0, 0, crop.Width, crop.Height );
        var cropOffset = new Vector2( -crop.Left, -crop.Top );

        foreach ( var shape in InDrawingOrder( shapes, drawingOrder ) )
        {
            stop.ThrowIfCancellationRequested( );

            var bounds = view.ToScreen( kinds.WorldBounds( shape, context ) );
            var pixels = toPixels.Transform( bounds ).Translate( cropOffset );
            if ( pixels.Intersect( image ) is { IsEmpty: false } part )
            {
                visible.Add( new( visible.Count + 1, shape, part, !image.Encloses( pixels ) ) );
            }
        }

        return visible;
    }

    private static IEnumerable<Shape> InDrawingOrder( ImmutableArray<Shape> shapes, ImmutableArray<ShapeId> drawingOrder )
    {
        if ( drawingOrder.IsDefaultOrEmpty )
        {
            return shapes;
        }

        var positions = new Dictionary<ShapeId, int>( drawingOrder.Length );
        for ( var index = 0; index < drawingOrder.Length; index++ )
        {
            positions.TryAdd( drawingOrder[index], index );
        }

        return shapes.OrderBy( shape => positions.GetValueOrDefault( shape.Id, int.MaxValue ) );
    }
}
