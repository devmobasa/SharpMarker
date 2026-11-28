using System.Collections.Immutable;

namespace SharpMarker.Domain.Kinds;

/// <summary>The pixel eraser's brush: round, or Wayscriber's rectangle, a square of the brush's width upright on the screen.</summary>
public enum EraserShape
{
    Round, Rectangle
}

/// <summary>
/// A pixel-eraser brush moving from <see cref="Start"/> to <see cref="End"/> in world coordinates; <see cref="Radius"/> is half its width, the
/// round brush's radius or half the side of the rectangle brush's square.
/// </summary>
public readonly record struct EraserSweep( Point2 Start, Point2 End, float Radius, EraserShape Shape = EraserShape.Round );

/// <summary>
/// Pixel-eraser geometry for freehand ink only (pen, highlighter and Shape Pen raw ink). A centerline point is erased where it comes
/// within half the stroke width of the area the brush sweeps: the round brush's capsule, or the rectangle brush's square moved along the
/// sweep; cut ends are interpolated on that boundary.
/// Other shape kinds are never cut, so a redaction or image can never be partially uncovered by this eraser.
/// </summary>
public static partial class StrokeErasing
{
    /// <summary>Remaining fragments whose centerline is shorter than this are slivers and are dropped with the erased ink.</summary>
    public const float MinimumPieceLength = 0.25f;

    public static bool CanErase( Shape shape ) => shape is StrokeShape;

    /// <summary>
    /// Returns null when the sweep leaves the ink unchanged; otherwise the remaining pieces in drawing order, empty when fully erased.
    /// The first piece keeps the stroke id. Every piece keeps its style, pressure samples, group and world position.
    /// </summary>
    public static ImmutableArray<Shape>? Cut( Shape shape, EraserSweep sweep )
    {
        if ( shape is not StrokeShape stroke || stroke.Points.IsDefaultOrEmpty || !float.IsFinite( sweep.Radius ) || sweep.Radius < 0 )
        {
            return null;
        }

        var bounds = Geometry.Bounds( stroke.Points.AsSpan( ) );
        if ( !stroke
                .Placement.Transform( bounds )
                .TryInverse( out var toLocal ) )
        {
            return null;
        }

        var strokeRadius = stroke.Style.Width / 2.0;
        if ( sweep.Shape == EraserShape.Rectangle )
        {
            return Cut( stroke, bounds, new SweptSquare( sweep, toLocal, strokeRadius ) );
        }

        return Cut( stroke, bounds, new Capsule( toLocal.Transform( sweep.Start ), toLocal.Transform( sweep.End ), sweep.Radius, strokeRadius ) );
    }

    private static ImmutableArray<Shape>? Cut<TBrush>( StrokeShape stroke, Rect2 bounds, TBrush brush ) where TBrush : struct, IEraserBrush
    {
        if ( !brush.Reaches( bounds ) )
        {
            return null;
        }

        if ( stroke.Points.Length == 1 )
        {
            return brush.Erases( Segment( stroke, 0, 0 ), out _, out _ ) ? [] : null;
        }

        return CutPolyline( stroke, bounds, brush );
    }

    private static ImmutableArray<Shape>? CutPolyline<TBrush>( StrokeShape stroke, Rect2 bounds, TBrush brush ) where TBrush : struct, IEraserBrush
    {
        var points = stroke.Points;
        List<(Position Start, Position End)>? kept = null;
        Position? open = null;
        for ( var index = 0; index < points.Length - 1; index++ )
        {
            if ( !brush.Erases( Segment( stroke, index, index + 1 ), out var from, out var to ) )
            {
                open ??= new( index, 0 );

                continue;
            }

            kept ??= [];
            if ( from > 0 )
            {
                kept.Add( (open ?? new( index, 0 ), new( index, from )) );
            }
            else if ( open is { } start )
            {
                kept.Add( (start, new( index, 0 )) );
            }

            open = to < 1 ? new( index, to ) : null;
        }

        if ( kept is null )
        {
            return null;
        }

        if ( open is { } last )
        {
            kept.Add( (last, new( points.Length - 1, 0 )) );
        }

        var pieces = ImmutableArray.CreateBuilder<Shape>( kept.Count );
        foreach ( var (start, end) in kept )
        {
            if ( Piece( stroke, bounds, start, end, pieces.Count == 0 ? stroke.Id : ShapeId.New( ) ) is { } piece )
            {
                pieces.Add( piece );
            }
        }

        return pieces.ToImmutable( );
    }

    private static StrokeShape? Piece( StrokeShape stroke, Rect2 sourceBounds, Position start, Position end, ShapeId id )
    {
        var source = stroke.Points;
        var last = end.T > 0 ? end.Index : end.Index - 1;
        var count = Math.Max( 0, last - start.Index ) + 2;
        var points = ImmutableArray.CreateBuilder<Point2>( count );
        points.Add( PointAt( source, start ) );
        for ( var index = start.Index + 1; index <= last; index++ )
        {
            points.Add( source[index] );
        }

        points.Add( PointAt( source, end ) );
        if ( points.Count < 2 || Length( points ) < MinimumPieceLength )
        {
            return null;
        }

        ImmutableArray<float>? pressure = null;
        if ( stroke.Pressure is { } samples && samples.Length == source.Length )
        {
            var values = ImmutableArray.CreateBuilder<float>( points.Count );
            values.Add( PressureAt( samples, start ) );
            for ( var index = start.Index + 1; index <= last; index++ )
            {
                values.Add( samples[index] );
            }

            values.Add( PressureAt( samples, end ) );
            pressure = values.MoveToImmutable( );
        }

        var geometry = points.MoveToImmutable( );

        return stroke with
        {
            Id = id,
            Placement = PiecePlacement( stroke.Placement, sourceBounds, Geometry.Bounds( geometry.AsSpan( ) ) ),
            Points = geometry,
            Pressure = pressure
        };
    }

    /// <summary>Keeps world positions: rotation is about each piece's own local-bounds centre, so its origin compensates.</summary>
    private static Placement PiecePlacement( Placement source, Rect2 sourceBounds, Rect2 pieceBounds )
    {
        if ( source.Rotation == 0 )
        {
            return source;
        }

        var (sin, cos) = Math.SinCos( ( double ) source.Rotation );
        var dx = ( double ) sourceBounds.Center.X - pieceBounds.Center.X;
        var dy = ( double ) sourceBounds.Center.Y - pieceBounds.Center.Y;
        var x = source.Origin.X + dx - (cos * dx - sin * dy);
        var y = source.Origin.Y + dy - (sin * dx + cos * dy);

        return source with { Origin = new( ( float ) x, ( float ) y ) };
    }

    private static Point2 PointAt( ImmutableArray<Point2> points, Position position )
    {
        if ( position.T == 0 )
        {
            return points[position.Index];
        }

        var start = points[position.Index];
        var end = points[position.Index + 1];

        return new( ( float ) (start.X + (( double ) end.X - start.X) * position.T), ( float ) (start.Y + (( double ) end.Y - start.Y) * position.T) );
    }

    private static float PressureAt( ImmutableArray<float> samples, Position position )
    {
        if ( position.T == 0 )
        {
            return samples[position.Index];
        }

        var start = samples[position.Index];
        var end = samples[position.Index + 1];

        return Math.Clamp( ( float ) (start + (( double ) end - start) * position.T), 0, 1 );
    }

    private static double Length( ImmutableArray<Point2>.Builder points )
    {
        var length = 0.0;
        for ( var index = 1; index < points.Count; index++ )
        {
            length += (points[index] - points[index - 1]).Length;
        }

        return length;
    }

    /// <summary>A position on the polyline: segment <see cref="Index"/> at parameter <see cref="T"/> in [0, 1).</summary>
    private readonly record struct Position( int Index, double T );

    private static TaperedSegment Segment( StrokeShape stroke, int start, int end ) =>
        new( stroke.Points[start], stroke.Points[end], RadiusAt( stroke, start ), RadiusAt( stroke, end ) );

    private static float RadiusAt( StrokeShape stroke, int index )
    {
        var radius = stroke.Style.Width / 2;
        if ( stroke.Pressure is { } pressure && pressure.Length == stroke.Points.Length )
        {
            radius *= pressure[index];
        }

        return radius;
    }

}
