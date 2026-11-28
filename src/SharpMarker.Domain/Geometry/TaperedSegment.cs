namespace SharpMarker.Domain;

/// <summary>The convex hull of two circles, with a radius that changes linearly between their centers.</summary>
public readonly record struct TaperedSegment( Point2 Start, Point2 End, float StartRadius, float EndRadius )
{
    public bool TryTangents( out TaperedQuad quad )
    {
        var dx = ( double ) End.X - Start.X;
        var dy = ( double ) End.Y - Start.Y;
        var length = Math.Sqrt( dx * dx + dy * dy );
        var difference = ( double ) StartRadius - EndRadius;
        if ( length == 0 || Math.Abs( difference ) >= length )
        {
            quad = default;

            return false;
        }

        var along = difference / length;
        var across = Math.Sqrt( Math.Max( 0, 1 - along * along ) );
        var ux = dx / length;
        var uy = dy / length;
        var leftX = ux * along + uy * across;
        var leftY = uy * along - ux * across;
        var rightX = ux * along - uy * across;
        var rightY = uy * along + ux * across;
        quad = new( Offset( Start, leftX, leftY, StartRadius ), Offset( End, leftX, leftY, EndRadius ),
            Offset( End, rightX, rightY, EndRadius ), Offset( Start, rightX, rightY, StartRadius ) );

        return true;
    }

    public bool HitTest( Point2 point, float tolerance = 0 )
    {
        var dx = ( double ) End.X - Start.X;
        var dy = ( double ) End.Y - Start.Y;
        var fx = ( double ) Start.X - point.X;
        var fy = ( double ) Start.Y - point.Y;
        var radius = ( double ) StartRadius + tolerance;
        var change = ( double ) EndRadius - StartRadius;
        var quadratic = dx * dx + dy * dy - change * change;
        var half = fx * dx + fy * dy - radius * change;
        var outside = fx * fx + fy * fy - radius * radius;
        var minimum = Math.Min( outside, quadratic + 2 * half + outside );
        if ( quadratic > 0 )
        {
            var t = Math.Clamp( -half / quadratic, 0, 1 );
            minimum = Math.Min( minimum, (quadratic * t + 2 * half) * t + outside );
        }

        return minimum <= 0;
    }

    private static Point2 Offset( Point2 point, double x, double y, float radius ) =>
        new( ( float ) (point.X + x * radius), ( float ) (point.Y + y * radius) );
}

/// <summary>The tangent quadrilateral in clockwise order, matching the circles used by the painter.</summary>
public readonly record struct TaperedQuad( Point2 StartLeft, Point2 EndLeft, Point2 EndRight, Point2 StartRight );
