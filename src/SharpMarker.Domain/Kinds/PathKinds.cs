using System.Collections.Immutable;

namespace SharpMarker.Domain.Kinds;

public sealed class StrokeKindModule( ) : ShapeKind<StrokeShape>( DrawingKindNames.Stroke,
    ShapeCapabilities.Resize | ShapeCapabilities.Rotate | ShapeCapabilities.Recolor | ShapeCapabilities.KeepAspect )
{
    protected override bool WithinEditingRange( StrokeShape shape ) => !shape.Points.IsDefault && shape.Points.All( Coordinate.Editable );

    protected override string Name( StrokeShape shape )
    {
        var text = DomainText.Captions;

        return shape.Kind == StrokeKind.Highlighter ? text.Highlighter : text.PenStroke;
    }

    protected override bool Equal( StrokeShape left, StrokeShape right ) =>
        left
            .Points.AsSpan( )
            .SequenceEqual( right.Points.AsSpan( ) ) &&
        (left.Pressure is null
            ? right.Pressure is null
            : right.Pressure is { } pressure &&
              left
                  .Pressure.Value.AsSpan( )
                  .SequenceEqual( pressure.AsSpan( ) )) &&
        (left with { Points = right.Points, Pressure = right.Pressure }).Equals( right );

    protected override ShapeInspection Inspection( StrokeShape shape ) => new(
        !shape.Points.IsDefaultOrEmpty &&
        Enum.IsDefined( shape.Kind ) &&
        (shape.Pressure is null ||
         !shape.Pressure.Value.IsDefault &&
         shape.Pressure.Value.Length == shape.Points.Length &&
         shape.Pressure.Value.All( pressure => float.IsFinite( pressure ) && pressure is >= 0 and <= 1 )), [] );

    protected override Rect2 Bounds( StrokeShape shape, ShapeContext context ) => Geometry.Bounds( shape.Points.AsSpan( ) );

    protected override bool Hit( StrokeShape shape, Point2 point, float tolerance, ShapeContext context )
    {
        if ( shape.Pressure is not { } pressure || pressure.Length != shape.Points.Length )
        {
            return Geometry.PolylineHit( shape.Points, point, tolerance + shape.Style.Width / 2 );
        }

        return IsPressureHit( shape.Points.AsSpan( ), pressure.AsSpan( ), point, shape.Style.Width / 2, tolerance );
    }

    private static bool IsPressureHit( ReadOnlySpan<Point2> points, ReadOnlySpan<float> pressure, Point2 point, float radius, float tolerance )
    {
        if ( points.IsEmpty )
        {
            return false;
        }

        // Valid pressure fractions are at most one, so the style radius bounds every tapered segment.
        var reach = ( double ) MathF.BitIncrement( tolerance + radius );
        for ( var index = 1; index < points.Length; index++ )
        {
            if ( !Geometry.IsNearSegment( point, points[index - 1], points[index], reach ) )
            {
                continue;
            }

            var segment = new TaperedSegment( points[index - 1], points[index], radius * pressure[index - 1], radius * pressure[index] );
            if ( segment.HitTest( point, tolerance ) )
            {
                return true;
            }
        }

        // Keep the terminal disc test used by the original loop, including its endpoint rounding behavior.
        var dotRadius = radius * pressure[^1];
        var dot = new TaperedSegment( points[^1], points[^1], dotRadius, dotRadius );

        return dot.HitTest( point, tolerance );
    }

    protected override StrokeShape ResizeGeometry( StrokeShape shape, Rect2 from, Rect2 to ) => shape with
    {
        Points = ImmutableArray.CreateRange( shape.Points, static ( point, frame ) => Map( point, frame.From, frame.To ), (From: from, To: to) )
    };
}
