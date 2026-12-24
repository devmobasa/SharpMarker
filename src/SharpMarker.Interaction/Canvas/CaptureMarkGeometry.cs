using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

public readonly record struct VisibleCaptureMark( int? Number, Shape Shape, Rect2 Pixels, bool Clipped, CaptureBadgeAnchor? Anchor );

/// <summary>Lists marks in the crop in number order, followed by any marks without a number.</summary>
public static class CaptureMarkGeometry
{
    public static List<VisibleCaptureMark> Read( Scene scene, ImmutableArray<ShapeId> drawingOrder, ShapeKindRegistry kinds,
        ShapeContext context, Viewport view, Affine2 toPixels, Rect2 crop, CancellationToken stop = default )
    {
        var visible = new List<VisibleCaptureMark>( );
        var image = new Rect2( 0, 0, crop.Width, crop.Height );
        var cropOffset = new Vector2( -crop.Left, -crop.Top );

        List<VisibleCaptureMark>? unnumbered = null;
        foreach ( var shape in InDrawingOrder( scene.Shapes, drawingOrder ) )
        {
            stop.ThrowIfCancellationRequested( );

            var number = scene.UnnumberedQuestionMarks.Contains( shape.Id ) ? ( int? ) null : visible.Count + 1;
            var item = WithinCrop( shape, number, kinds, context, view, toPixels, image, cropOffset );
            if ( item is not { } mark )
            {
                continue;
            }

            if ( number is null )
            {
                unnumbered ??= [];
                unnumbered.Add( mark );
            }
            else
            {
                visible.Add( mark );
            }
        }

        if ( unnumbered is not null )
        {
            visible.AddRange( unnumbered );
        }

        return visible;
    }

    private static VisibleCaptureMark? WithinCrop( Shape shape, int? number, ShapeKindRegistry kinds, ShapeContext context, Viewport view,
        Affine2 toPixels, Rect2 image, Vector2 cropOffset )
    {
        var kind = kinds.For( shape );
        var local = kind.LocalBounds( shape, context );
        var placement = shape.Placement.Transform( local );
        var bounds = view.ToScreen( placement.Transform( local ) );
        var pixels = toPixels.Transform( bounds ).Translate( cropOffset );
        var localToPixels = LocalToPixels( placement, view, toPixels, cropOffset );
        var anchor = CaptureBadgeAnchor.For( shape, kind, context, pixels, localToPixels );
        if ( pixels.IsEmpty && anchor is { } path )
        {
            pixels = pixels.Inflate( path.Clearance );
        }

        return pixels.Intersect( image ) is { IsEmpty: false } part ? new( number, shape, part, !image.Encloses( pixels ), anchor ) : null;
    }

    private static Affine2 LocalToPixels( Affine2 placement, Viewport view, Affine2 toPixels, Vector2 cropOffset ) => placement
        .Then( Affine2.Scale( view.Zoom, view.Zoom ) )
        .Then( Affine2.Translation( view.Origin ) )
        .Then( toPixels )
        .Then( Affine2.Translation( cropOffset ) );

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
