namespace SharpMarker.Domain.Kinds;

internal static class RotatedIntersections
{
    internal static bool Box( Rect2 local, Placement placement, Rect2 box )
    {
        Span<Point2> shape = stackalloc Point2[4];
        Corners( local, placement.Transform( local ), shape );
        Span<Point2> target = stackalloc Point2[4];
        Corners( box, Affine2.Identity, target );
        for ( var index = 0; index < 4; index++ )
        {
            if ( Separated( shape, target, shape[(index + 1) % 4] - shape[index] ) || Separated( shape, target, target[(index + 1) % 4] - target[index] ) )
            {
                return false;
            }
        }

        return true;
    }

    private static bool Separated( ReadOnlySpan<Point2> first, ReadOnlySpan<Point2> second, Vector2 edge )
    {
        var firstMin = float.PositiveInfinity;
        var firstMax = float.NegativeInfinity;
        var secondMin = float.PositiveInfinity;
        var secondMax = float.NegativeInfinity;
        foreach ( var point in first )
        {
            var projected = point.X * -edge.Y + point.Y * edge.X;
            firstMin = MathF.Min( firstMin, projected );
            firstMax = MathF.Max( firstMax, projected );
        }

        foreach ( var point in second )
        {
            var projected = point.X * -edge.Y + point.Y * edge.X;
            secondMin = MathF.Min( secondMin, projected );
            secondMax = MathF.Max( secondMax, projected );
        }

        return firstMax < secondMin || secondMax < firstMin;
    }

    internal static bool Ellipse( Rect2 local, Placement placement, Rect2 box )
    {
        if ( local.Width <= 0 ||
             local.Height <= 0 ||
             !placement
                 .Transform( local )
                 .TryInverse( out var inverse ) )
        {
            return Box( local, placement, box );
        }

        var normalized = inverse
            .Then( Affine2.Translation( new( -local.Center.X, -local.Center.Y ) ) )
            .Then( Affine2.Scale( 2 / local.Width, 2 / local.Height ) );

        Span<Point2> corners = stackalloc Point2[4];
        Corners( box, normalized, corners );
        var positive = false;
        var negative = false;
        for ( var index = 0; index < 4; index++ )
        {
            var start = corners[index];
            var end = corners[(index + 1) % 4];
            if ( Geometry.SegmentDistance( default, start, end ) <= 1 )
            {
                return true;
            }

            var cross = start.X * end.Y - start.Y * end.X;
            positive |= cross > 0;
            negative |= cross < 0;
        }

        return !(positive && negative);
    }

    private static void Corners( Rect2 box, Affine2 transform, Span<Point2> corners )
    {
        corners[0] = transform.Transform( new Point2( box.Left, box.Top ) );
        corners[1] = transform.Transform( new Point2( box.Right, box.Top ) );
        corners[2] = transform.Transform( new Point2( box.Right, box.Bottom ) );
        corners[3] = transform.Transform( new Point2( box.Left, box.Bottom ) );
    }
}
