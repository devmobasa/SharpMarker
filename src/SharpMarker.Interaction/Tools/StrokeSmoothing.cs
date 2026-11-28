using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;

namespace SharpMarker.Interaction.Tools;

public static class StrokeSmoothing
{
    private const int MinimumSmoothedPoints = 3;

    public static StrokeShape Finish( StrokeShape stroke, int passes )
    {
        ArgumentOutOfRangeException.ThrowIfNegative( passes );
        ArgumentOutOfRangeException.ThrowIfGreaterThan( passes, 6 );
        if ( stroke.Pressure is { } pressure && pressure.Length != stroke.Points.Length )
        {
            throw new ArgumentException( "Pressure must match stroke points.", nameof( stroke ) );
        }

        var points = SmoothPoints( stroke.Points, passes );
        if ( stroke.Pressure is not null )
        {
            // Pressure ink retains every point, so smoothing never changes its pressure mapping.
            return passes == 0 ? stroke : stroke with { Points = points };
        }

        var indices = SimplifiedIndices( points.AsSpan( ) );

        return stroke with { Points = [.. indices.Select( index => points[index] )] };
    }

    private static ImmutableArray<Point2> SmoothPoints( ImmutableArray<Point2> points, int passes )
    {
        if ( passes == 0 || points.IsEmpty )
        {
            return points;
        }

        var x = new double[points.Length];
        var y = new double[points.Length];
        for ( var index = 0; index < points.Length; index++ )
        {
            x[index] = points[index].X;
            y[index] = points[index].Y;
        }

        for ( var pass = 0; pass < passes; pass++ )
        {
            Smooth( x );
            Smooth( y );
        }

        var result = ImmutableArray.CreateBuilder<Point2>( points.Length );
        for ( var index = 0; index < points.Length; index++ )
        {
            result.Add( new( ( float ) x[index], ( float ) y[index] ) );
        }

        return result.MoveToImmutable( );
    }

    private static void Smooth( double[] values )
    {
        if ( values.Length < MinimumSmoothedPoints )
        {
            return;
        }

        // Keep the old left sample so each window reads only values from the preceding pass.
        var previous = values[0];
        for ( var index = 1; index < values.Length - 1; index++ )
        {
            var current = values[index];
            values[index] = previous * .25 + current * .5 + values[index + 1] * .25;
            previous = current;
        }
    }

    private static int[] SimplifiedIndices( ReadOnlySpan<Point2> points )
    {
        if ( points.Length <= 2 )
        {
            return [.. Enumerable.Range( 0, points.Length )];
        }

        var keep = new bool[points.Length];
        keep[0] = true;
        keep[^1] = true;
        var ranges = new Stack<(int Start, int End)>( );
        ranges.Push( (0, points.Length - 1) );
        while ( ranges.TryPop( out var range ) )
        {
            var furthest = -1;
            var maximum = 0.4f;
            for ( var index = range.Start + 1; index < range.End; index++ )
            {
                var distance = StrokeGeometry.Distance( points[index], points[range.Start], points[range.End] );
                if ( distance > maximum )
                {
                    maximum = distance;
                    furthest = index;
                }
            }

            if ( furthest >= 0 )
            {
                keep[furthest] = true;
                ranges.Push( (range.Start, furthest) );
                ranges.Push( (furthest, range.End) );
            }
        }

        return
        [
            .. Enumerable
                .Range( 0, points.Length )
                .Where( index => keep[index] )
        ];
    }
}
