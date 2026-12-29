using Wayscriber.Domain;

namespace Wayscriber.Interaction.Tools.ShapeRecognition;

/// <summary>Pure, bounded stroke recognition adapted from Wayscriber. See licenses/Wayscriber-MIT.txt.</summary>
public static partial class ShapeRecognizer
{
    private sealed record Fit( Shape Shape, double Error, bool Oval = false );

    private readonly record struct Box( double Left, double Top, double Width, double Height )
    {
        internal double Diameter => Math.Max( Width, Height );

        internal DPoint Center => new( Left + Width / 2, Top + Height / 2 );
    }

    internal readonly record struct DPoint( double X, double Y )
    {
        public static DPoint operator +( DPoint a, DPoint b ) => new( a.X + b.X, a.Y + b.Y );

        public static DPoint operator -( DPoint a, DPoint b ) => new( a.X - b.X, a.Y - b.Y );

        public static DPoint operator *( DPoint a, double scale ) => new( a.X * scale, a.Y * scale );

        internal double Length => Math.Sqrt( X * X + Y * Y );

        internal Point2 Rounded => new( ( float ) Math.Round( X, MidpointRounding.AwayFromZero ), ( float ) Math.Round( Y, MidpointRounding.AwayFromZero ) );
    }

    public static Shape? Recognize( IReadOnlyList<Point2> points, StrokeShape ink, int sensitivity ) => Recognize( points, ink, sensitivity, 1 );

    internal static Shape? Recognize( IReadOnlyList<Point2> points, StrokeShape ink, int sensitivity, float zoom )
    {
        if ( points.Count < 2 )
        {
            return null;
        }

        var path = CopyPath( points, zoom );
        var box = Bounds( path );
        var level = Math.Clamp( sensitivity, 0, 4 );
        var length = Length( path );
        if ( path.Length >= 8 && box is { Width: >= 24, Height: >= 24 } && Closed( path, box, length, ink, level ) is { } closed )
        {
            return closed;
        }

        var first = path[0];
        var last = path[^1];
        var chord = (last - first).Length;
        if ( chord < 16 || ResampledLength( path ) > chord * (1.08 + 0.04 * level) )
        {
            return null;
        }

        var deviation = path.Max( point => Math.Abs( Cross( point - first, last - first ) ) / chord );
        if ( deviation > Math.Max( chord * (0.04 + 0.02 * level), 4 ) || Oscillates( path, first, last, chord ) )
        {
            return null;
        }

        if ( Math.Abs( last.Y - first.Y ) <= chord * 0.12 )
        {
            last = last with { Y = first.Y };
        }
        else if ( Math.Abs( last.X - first.X ) <= chord * 0.12 )
        {
            last = last with { X = first.X };
        }

        return new LineShape
        {
            Id = ink.Id,
            Placement = ink.Placement,
            Style = ink.Style,
            Start = first.Rounded,
            End = last.Rounded
        };
    }

    private static bool Oscillates( DPoint[] path, DPoint first, DPoint last, double chord )
    {
        var sign = 0;
        var crossings = 0;

        // Ignore small pen tremor; repeated significant sides of the chord are an underline, not a bowed line.
        var threshold = Math.Max( 4, chord * .015 );
        foreach ( var point in path )
        {
            var distance = Cross( point - first, last - first ) / chord;
            if ( Math.Abs( distance ) < threshold )
            {
                continue;
            }

            var next = Math.Sign( distance );
            if ( sign != 0 && sign != next && ++crossings >= 3 )
            {
                return true;
            }

            sign = next;
        }

        return false;
    }

    private static DPoint[] CopyPath( IReadOnlyList<Point2> points, float zoom )
    {
        var path = new DPoint[points.Count];
        if ( points is Point2[] array )
        {
            CopySpan( array, path, zoom );

            return path;
        }

        CopySequence( points, path, zoom );

        return path;
    }

    private static void CopySpan( ReadOnlySpan<Point2> points, DPoint[] path, float zoom )
    {
        if ( zoom == 1 )
        {
            for ( var index = 0; index < points.Length; index++ )
            {
                var point = points[index];
                path[index] = new( point.X, point.Y );
            }

            return;
        }

        for ( var index = 0; index < points.Length; index++ )
        {
            var point = points[index];
            path[index] = new( ( float ) (point.X * zoom), ( float ) (point.Y * zoom) );
        }
    }

    private static void CopySequence( IReadOnlyList<Point2> points, DPoint[] path, float zoom )
    {
        var written = 0;
        if ( zoom == 1 )
        {
            foreach ( var point in points )
            {
                path[written++] = new( point.X, point.Y );
            }

            return;
        }

        foreach ( var point in points )
        {
            path[written++] = new( ( float ) (point.X * zoom), ( float ) (point.Y * zoom) );
        }
    }

    private static Shape? Closed( DPoint[] path, Box box, double length, StrokeShape ink, int level )
    {
        var coverage = Coverage( path, box );
        if ( FitLap( path, box, length, ink, level, coverage, hasCoverage: true ) is { } fit )
        {
            return fit.Shape;
        }

        var end = coverage?.LapEnd;
        if ( end is null || end + 1 >= path.Length )
        {
            return null;
        }

        var lap = path[..(end.Value + 1)];
        var lapBox = Bounds( lap );
        var fitted = FitLap( lap, lapBox, Length( lap ), ink, level );

        return fitted is { Oval: true } && FollowsLap( path, end.Value, lapBox ) ? fitted.Shape : null;
    }

    private static Fit? FitLap( DPoint[] path, Box box, double length, StrokeShape ink, int level, AngularTravel? knownCoverage = null,
        bool hasCoverage = false )
    {
        if ( path.Length < 8 || box.Width < 24 || box.Height < 24 || (path[0] - path[^1]).Length > box.Diameter * (0.12 + 0.05 * level) )
        {
            return null;
        }

        Fit? ellipse = null;
        Fit? rectangle = null;
        var coverage = hasCoverage ? knownCoverage : Coverage( path, box );
        if ( coverage is not null &&
             Math.Abs( coverage.Winding ) / Math.Tau is >= 0.8 and <= 1.2 &&
             coverage.Travel <= Math.Abs( coverage.Winding ) * 1.5 )
        {
            ellipse = Ellipse( path, box, length, ink, level );
            rectangle = Rectangle( path, box, length, ink, level );
        }

        var samples = ResampleClosed( path, length );
        rectangle ??= RoughRectangle( path, samples, box, ink, level );
        var triangle = Triangle( path, samples, box, ink, level );
        var best = ellipse;
        foreach ( var candidate in new[] { rectangle, triangle } )
        {
            if ( candidate is not null && (best is null || candidate.Error < best.Error) )
            {
                best = candidate;
            }
        }

        return best;
    }

    private static Box Bounds( DPoint[] points )
    {
        var left = points[0].X;
        var right = left;
        var top = points[0].Y;
        var bottom = top;
        for ( var index = 1; index < points.Length; index++ )
        {
            var point = points[index];
            if ( point.X < left )
            {
                left = point.X;
            }

            if ( point.X > right )
            {
                right = point.X;
            }

            if ( point.Y < top )
            {
                top = point.Y;
            }

            if ( point.Y > bottom )
            {
                bottom = point.Y;
            }
        }

        return new( left, top, right - left, bottom - top );
    }

    private static double Length( DPoint[] points )
    {
        var length = 0d;
        for ( var index = 1; index < points.Length; index++ )
        {
            length += (points[index] - points[index - 1]).Length;
        }

        return length;
    }

    private static double ResampledLength( DPoint[] points )
    {
        var anchor = points[0];
        var length = 0d;
        foreach ( var point in points.AsSpan( 1 ) )
        {
            var segment = (point - anchor).Length;
            if ( segment >= 4 )
            {
                length += segment;
                anchor = point;
            }
        }

        return length + (points[^1] - anchor).Length;
    }

    private static double Cross( DPoint a, DPoint b ) => a.X * b.Y - a.Y * b.X;

    private static double SegmentDistance( DPoint point, DPoint a, DPoint b )
    {
        var edge = b - a;
        var square = edge.X * edge.X + edge.Y * edge.Y;
        var delta = point - a;
        var fraction = square <= 0 ? 0 : Math.Clamp( (delta.X * edge.X + delta.Y * edge.Y) / square, 0, 1 );

        return (point - (a + edge * fraction)).Length;
    }

    private static Placement At( StrokeShape ink, DPoint origin ) =>
        new( ink.Placement.Origin + new Vector2( ( float ) origin.X, ( float ) origin.Y ), ink.Placement.Rotation );
}
