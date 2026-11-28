using System.Collections.Immutable;

namespace SharpMarker.Domain.Kinds;

public sealed class LineKind( ) : ShapeKind<LineShape>( DrawingKindNames.Line, ShapeCapabilities.Resize | ShapeCapabilities.Rotate | ShapeCapabilities.Recolor )
{
    public override IReadOnlyList<HandleSpec> Handles( Shape shape, ShapeContext context )
    {
        var path = ( LineShape ) shape;

        return [new( new( DrawingHandleNames.Start ), path.Start ), new( new( DrawingHandleNames.End ), path.End )];
    }

    public override Shape MoveHandle( Shape shape, HandleId handle, Point2 point, HandleOptions options, ShapeContext context )
    {
        if ( !Coordinate.Editable( point ) )
        {
            return shape;
        }

        var path = ( LineShape ) shape;
        if ( handle.Value is not (DrawingHandleNames.Start or DrawingHandleNames.End) )
        {
            throw new ArgumentException( "Unknown endpoint", nameof( handle ) );
        }

        var fixedPoint = handle.Value == DrawingHandleNames.Start ? path.End : path.Start;
        var oldPoint = handle.Value == DrawingHandleNames.Start ? path.Start : path.End;
        if ( options.Snap )
        {
            var slope = oldPoint - fixedPoint;
            var length = slope.Length;
            if ( length > 0 )
            {
                var delta = point - fixedPoint;
                var scale = (delta.X * slope.X + delta.Y * slope.Y) / (length * length);
                point = fixedPoint + slope * scale;
            }
        }

        var changed = handle.Value == DrawingHandleNames.Start ? path with { Start = point } : path with { End = point };

        return ShapeTransforms.ApplyLocalChange( path, changed, Bounds( path, context ), Bounds( changed, context ), fixedPoint, fixedPoint );
    }

    protected override bool WithinEditingRange( LineShape shape ) =>
        Coordinate.Editable( shape.Start ) && Coordinate.Editable( shape.End );

    protected override Rect2 Bounds( LineShape shape, ShapeContext context ) => Rect2.FromPoints( shape.Start, shape.End );

    protected override bool Hit( LineShape shape, Point2 point, float tolerance, ShapeContext context ) =>
        Geometry.SegmentDistance( point, shape.Start, shape.End ) <= tolerance + shape.Style.Width / 2;

    protected override LineShape ResizeGeometry( LineShape shape, Rect2 from, Rect2 to ) => shape with
    {
        Start = Map( shape.Start, from, to ),
        End = Map( shape.End, from, to )
    };

    /// <summary>
    /// A line onto the paper where the stroke it was recognized from began and ended, as Wayscriber decides it, not where the line was levelled
    /// to; else the line as recognized.
    /// </summary>
    protected override LineShape Snapped( LineShape shape, PaperLattice lattice, (Point2 Start, Point2 End) drawn )
    {
        var origin = shape.Placement.Origin;

        return lattice.Line( origin, new( drawn.Start.X - origin.X, drawn.Start.Y - origin.Y ), new( drawn.End.X - origin.X, drawn.End.Y - origin.Y ) ) is var (
            start, end)
            ? shape with { Start = start, End = end }
            : shape;
    }
}
