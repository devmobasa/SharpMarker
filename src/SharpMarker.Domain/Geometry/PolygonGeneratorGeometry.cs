using System.Collections.Immutable;

namespace SharpMarker.Domain;

/// <summary>Pure generator geometry. Vertices remain the persisted source of truth.</summary>
public static class PolygonGeneratorGeometry
{
    public static ImmutableArray<Point2> Generate( PolygonGenerator generator, Point2 start, Point2 end, bool constrain = false )
    {
        if ( !Enum.IsDefined( generator.Kind ) || generator.Kind == PolygonGeneratorKind.Freeform || generator.Sides is < 3 or > 12 )
        {
            throw new ArgumentException( "Invalid polygon generator.", nameof( generator ) );
        }

        var delta = end - start;
        if ( constrain )
        {
            var width = MathF.Max( MathF.Abs( delta.X ), MathF.Abs( delta.Y ) );
            var height = generator.Kind == PolygonGeneratorKind.Triangle ? width * MathF.Sqrt( 3 ) / 2 : width;
            end = new( start.X + MathF.CopySign( width, delta.X ), start.Y + MathF.CopySign( height, delta.Y ) );
        }

        var box = Rect2.FromPoints( start, end );
        var skew = MathF.Min( box.Width, MathF.Max( 1, box.Width / 4 ) );

        return generator.Kind switch
        {
            PolygonGeneratorKind.Triangle => [new( box.Center.X, start.Y ), new( box.Left, end.Y ), new( box.Right, end.Y )],
            PolygonGeneratorKind.Rhombus =>
            [
                new( box.Center.X, box.Top ), new( box.Right, box.Center.Y ),
                new( box.Center.X, box.Bottom ), new( box.Left, box.Center.Y )
            ],
            PolygonGeneratorKind.Parallelogram when end.X >= start.X =>
            [
                new( box.Left + skew, box.Top ), new( box.Right, box.Top ),
                new( box.Right - skew, box.Bottom ), new( box.Left, box.Bottom )
            ],
            PolygonGeneratorKind.Parallelogram =>
            [
                new( box.Left, box.Top ), new( box.Right - skew, box.Top ),
                new( box.Right, box.Bottom ), new( box.Left + skew, box.Bottom )
            ],
            _ => Regular( box, generator.Sides )
        };
    }

    public static ImmutableArray<Point2> Regular( Rect2 box, int sides )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan( sides, 3 );
        ArgumentOutOfRangeException.ThrowIfGreaterThan( sides, 12 );
        var radius = MathF.Min( box.Width, box.Height ) / 2;

        return
        [
            .. Enumerable
                .Range( 0, sides )
                .Select( index =>
                {
                    var angle = -MathF.PI / 2 + index * 2 * MathF.PI / sides;

                    return new Point2( box.Center.X + radius * MathF.Cos( angle ), box.Center.Y + radius * MathF.Sin( angle ) );
                } )
        ];
    }

    public static ImmutableArray<Point2> Parallelogram( Rect2 box, float skew ) => skew >= 0
        ? [new( box.Left + skew, box.Top ), new( box.Right, box.Top ), new( box.Right - skew, box.Bottom ), new( box.Left, box.Bottom )]
        : [new( box.Left, box.Top ), new( box.Right + skew, box.Top ), new( box.Right, box.Bottom ), new( box.Left - skew, box.Bottom )];

    public static bool NonCollinear( IReadOnlyList<Point2> vertices )
    {
        if ( vertices.Count < 3 )
        {
            return false;
        }

        var start = vertices[0];
        var next = 1;
        while ( next < vertices.Count && vertices[next] == start )
        {
            next++;
        }

        if ( next == vertices.Count )
        {
            return false;
        }

        var axis = vertices[next] - start;
        for ( var index = next + 1; index < vertices.Count; index++ )
        {
            var point = vertices[index] - start;
            if ( Math.Abs( ( double ) axis.X * point.Y - ( double ) axis.Y * point.X ) > 0.0001 )
            {
                return true;
            }
        }

        return false;
    }
}
