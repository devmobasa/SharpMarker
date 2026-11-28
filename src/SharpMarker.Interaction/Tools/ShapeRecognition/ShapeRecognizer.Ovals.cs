using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tools.ShapeRecognition;

public static partial class ShapeRecognizer
{
    private sealed record AngularTravel( double Winding, double Travel, int? LapEnd );

    private static double DeltaAngle( double previous, double angle )
    {
        var delta = (angle - previous + Math.PI) % Math.Tau;

        return (delta < 0 ? delta + Math.Tau : delta) - Math.PI;
    }

    private static DPoint Normalized( DPoint point, Box box ) => new( (point.X - box.Center.X) / (box.Width / 2), (point.Y - box.Center.Y) / (box.Height / 2) );

    private static AngularTravel? Coverage( DPoint[] path, Box box )
    {
        var winding = 0d;
        var travel = 0d;
        int? lapEnd = null;
        double? previous = null;
        for ( var index = 0; index < path.Length; index++ )
        {
            var point = Normalized( path[index], box );
            var angle = Math.Atan2( point.Y, point.X );
            if ( previous is { } last )
            {
                var delta = DeltaAngle( last, angle );
                if ( Math.Abs( delta ) > Math.PI / 2 + 0.1 )
                {
                    return null;
                }

                winding += delta;
                travel += Math.Abs( delta );
                if ( lapEnd is null && Math.Abs( winding ) >= Math.Tau - 1e-9 )
                {
                    lapEnd = index;
                }
            }

            previous = angle;
        }

        return new( winding, travel, lapEnd );
    }

    private static Fit? Ellipse( DPoint[] path, Box box, double length, StrokeShape ink, int level )
    {
        var rx = box.Width / 2;
        var ry = box.Height / 2;
        if ( Math.Max( rx, ry ) / Math.Min( rx, ry ) > 2.5 || HasPolygonCorners( path, box ) )
        {
            return null;
        }

        var circumference = Math.PI * (3 * (rx + ry) - Math.Sqrt( (3 * rx + ry) * (rx + 3 * ry) ));
        if ( length < circumference * (0.74 - 0.03 * level) || length > circumference * (1.3 + 0.05 * level) )
        {
            return null;
        }

        var error = 0d;
        var worst = 0d;
        foreach ( var point in path )
        {
            var deviation = Math.Abs( Normalized( point, box )
                                          .Length -
                                      1 );

            error += deviation;
            worst = Math.Max( worst, deviation );
        }

        error /= path.Length;
        if ( error > 0.07 + 0.025 * level || worst > 0.2 + 0.05 * level )
        {
            return null;
        }

        if ( Math.Max( rx, ry ) / Math.Min( rx, ry ) <= 1.1 )
        {
            rx = ry = (rx + ry) / 2;
        }

        return new( new EllipseShape
        {
            Id = ink.Id,
            Style = ink.Style,
            Placement = At( ink, box.Center - new DPoint( rx, ry ) ),
            Size = new( ( float ) (2 * rx), ( float ) (2 * ry) )
        }, error, true );
    }

    private static bool HasPolygonCorners( DPoint[] path, Box box )
    {
        var segment = Math.Max( Math.Min( box.Width, box.Height ) * 0.08, 3 );
        var corners = 0;
        for ( var index = 2; index < path.Length; index++ )
        {
            var a = path[index - 1] - path[index - 2];
            var b = path[index] - path[index - 1];
            if ( Math.Min( a.Length, b.Length ) < segment )
            {
                continue;
            }

            if ( a.X * b.X + a.Y * b.Y < 0.25 * a.Length * b.Length && ++corners >= 3 )
            {
                return true;
            }
        }

        return false;
    }

    private static bool FollowsLap( DPoint[] path, int end, Box box )
    {
        if ( Coverage( path, box ) is not { } coverage ||
             Math.Abs( coverage.Winding ) > Math.Tau * 1.52 ||
             coverage.Travel > Math.Abs( coverage.Winding ) * 1.5 )
        {
            return false;
        }

        var direction = Math.Sign( coverage.Winding );
        var start = Normalized( path[0], box );
        var startAngle = Math.Atan2( start.Y, start.X );
        var previous = startAngle;
        var winding = 0d;
        var position = 0d;
        var profile = new List<DPoint> { new( 0, start.Length ) };
        for ( var index = 1; index <= end; index++ )
        {
            var point = Normalized( path[index], box );
            var angle = Math.Atan2( point.Y, point.X );
            winding += DeltaAngle( previous, angle ) * direction;
            if ( winding > position )
            {
                profile.Add( new( winding, point.Length ) );
                position = winding;
            }

            previous = angle;
        }

        if ( position < Math.Tau )
        {
            profile.Add( new( Math.Tau, start.Length ) );
        }

        var margin = Math.Max( Math.Min( box.Width, box.Height ) / 2 * 0.08, 2 );
        foreach ( var raw in path.AsSpan( end + 1 ) )
        {
            var point = Normalized( raw, box );
            var angle = Math.Atan2( point.Y, point.X );
            var progress = ((angle - startAngle) * direction) % Math.Tau;
            progress = progress < 0 ? progress + Math.Tau : progress;
            var upper = PartitionPoint( profile, progress );
            if ( upper == profile.Count )
            {
                return false;
            }

            var expected = start.Length;
            if ( upper > 0 )
            {
                var a = profile[upper - 1];
                var b = profile[upper];
                expected = a.Y + (b.Y - a.Y) * (progress - a.X) / (b.X - a.X);
            }

            var ray = new DPoint( box.Width / 2 * Math.Cos( angle ), box.Height / 2 * Math.Sin( angle ) ).Length;
            if ( Math.Abs( point.Length - expected ) * ray > margin )
            {
                return false;
            }
        }

        return true;
    }

    private static int PartitionPoint( IReadOnlyList<DPoint> profile, double progress )
    {
        var lower = 0;
        var upper = profile.Count;
        while ( lower < upper )
        {
            var middle = lower + (upper - lower) / 2;
            if ( profile[middle].X < progress )
            {
                lower = middle + 1;
            }
            else
            {
                upper = middle;
            }
        }

        return lower;
    }
}
