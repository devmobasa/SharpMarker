namespace Wayscriber.Interaction.Tools.ShapeRecognition;

public static partial class ShapeRecognizer
{
    private sealed record FittedLine( DPoint Origin, DPoint Direction );

    private sealed record SidedFit( DPoint[] Samples, int[] Corners, FittedLine[] Lines, DPoint[] Vertices )
    {
        internal double[] SideLengths => Vertices
            .Select( ( point, index ) => (point - Vertices[(index + 1) % Vertices.Length]).Length )
            .ToArray( );

        internal bool CornersDrawn( double reach )
        {
            var sides = SideLengths;
            for ( var index = 0; index < Vertices.Length; index++ )
            {
                var nearest = Samples
                    .Select( ( point, sample ) => SegmentDistance( Vertices[index], point, Samples[(sample + 1) % Samples.Length] ) )
                    .Min( );

                if ( nearest > Math.Min( sides[index], sides[(index + sides.Length - 1) % sides.Length] ) * reach )
                {
                    return false;
                }
            }

            return true;
        }

        internal (double Mean, double Worst) Deviation( double scale )
        {
            var total = 0d;
            var worst = 0d;
            for ( var side = 0; side < Corners.Length; side++ )
            {
                var end = side + 1 < Corners.Length ? Corners[side + 1] : Corners[0] + Samples.Length;
                for ( var index = Corners[side]; index < end; index++ )
                {
                    var error = SegmentDistance( Samples[index % Samples.Length], Vertices[side], Vertices[(side + 1) % Vertices.Length] ) / scale;
                    total += error;
                    worst = Math.Max( worst, error );
                }
            }

            return (total / Samples.Length, worst);
        }
    }

    private static DPoint[] ResampleClosed( DPoint[] points, double pathLength )
    {
        var total = pathLength + (points[^1] - points[0]).Length;
        var step = total / 96;
        var result = new List<DPoint>( 96 );
        var walked = 0d;
        for ( var index = 0; index < points.Length; index++ )
        {
            var start = points[index];
            var end = points[(index + 1) % points.Length];
            var length = (end - start).Length;
            if ( length == 0 )
            {
                continue;
            }

            while ( result.Count < 96 && step * result.Count <= walked + length )
            {
                result.Add( start + (end - start) * ((step * result.Count - walked) / length) );
            }

            walked += length;
        }

        return [.. result];
    }

    private static int Farthest( DPoint[] samples, Func<DPoint, double> measure )
    {
        var best = double.NegativeInfinity;
        var found = 0;
        for ( var index = 0; index < samples.Length; index++ )
        {
            var value = measure( samples[index] );
            if ( value >= best )
            {
                best = value;
                found = index;
            }
        }

        return found;
    }

    private static SidedFit? FitSides( DPoint[] samples, int[] corners )
    {
        corners = corners
            .Distinct( )
            .Order( )
            .ToArray( );

        if ( samples.Length != 96 || corners.Length < 3 )
        {
            return null;
        }

        var lines = new FittedLine[corners.Length];
        for ( var side = 0; side < corners.Length; side++ )
        {
            var start = corners[side];
            var end = side + 1 < corners.Length ? corners[side + 1] : corners[0] + samples.Length;
            if ( end - start < 6 )
            {
                return null;
            }

            var trim = ( int ) ((end - start) * 0.2);
            var points = Enumerable
                .Range( start + trim, end - start - 2 * trim + 1 )
                .Select( index => samples[index % samples.Length] )
                .ToArray( );

            var origin = new DPoint( points.Sum( point => point.X / points.Length ), points.Sum( point => point.Y / points.Length ) );
            var xx = points.Sum( point => (point.X - origin.X) * (point.X - origin.X) );
            var yy = points.Sum( point => (point.Y - origin.Y) * (point.Y - origin.Y) );
            var xy = points.Sum( point => (point.X - origin.X) * (point.Y - origin.Y) );
            var angle = 0.5 * Math.Atan2( 2 * xy, xx - yy );
            lines[side] = new( origin, new( Math.Cos( angle ), Math.Sin( angle ) ) );
        }

        var vertices = new DPoint[corners.Length];
        for ( var index = 0; index < vertices.Length; index++ )
        {
            var a = lines[(index + vertices.Length - 1) % vertices.Length];
            var b = lines[index];
            var denominator = Cross( a.Direction, b.Direction );
            if ( Math.Abs( denominator ) < 0.05 )
            {
                return null;
            }

            vertices[index] = a.Origin + a.Direction * (Cross( b.Origin - a.Origin, b.Direction ) / denominator);
        }

        return new( samples, corners, lines, vertices );
    }
}
