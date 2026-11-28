using System.Runtime.CompilerServices;

namespace SharpMarker.Domain.Kinds;

public static partial class StrokeErasing
{
    /// <summary>A square moved along a sweep has at most six corners: four, and one more where its leading edges turn to its trailing ones.</summary>
    private const int MaximumSquareCorners = 6;

    /// <summary>The corners of a swept square, in order round it.</summary>
    [InlineArray( MaximumSquareCorners )]
    private struct SquareCorners
    {
        private Point2 _corner;
    }

    /// <summary>
    /// Wayscriber's rectangle brush swept in local space: the square of the brush's width, upright on the screen, moved from the sweep's
    /// start to its end, which covers the convex shape round the square at both ends. Ink is erased where its centerline comes within its
    /// stroke radius of that shape, from inside it or beside an edge.
    /// </summary>
    private readonly struct SweptSquare : IEraserBrush
    {
        private readonly SquareCorners _corners;

        private readonly int _count;

        private readonly Point2 _center;

        private readonly Rect2 _extent;

        private readonly double _maximumStrokeRadius;

        /// <param name="sweep">The brush's move in world coordinates; its radius is half the square's side.</param>
        /// <param name="toLocal">From world coordinates to the stroke's own.</param>
        /// <param name="maximumStrokeRadius">Half the stroke's width, the most any of its segments reaches.</param>
        public SweptSquare( EraserSweep sweep, Affine2 toLocal, double maximumStrokeRadius )
        {
            var corners = default( SquareCorners );
            var count = 0;
            var half = sweep.Radius;
            var move = sweep.End - sweep.Start;

            // Corners clockwise on the screen from top left; edge i runs from corner i to corner i + 1 and leads the move when its outward
            // normal points along it. A corner between a trailing and a leading edge stays at both ends, joined by an edge along the move.
            ReadOnlySpan<(float X, float Y)> offsets = [(-half, -half), (half, -half), (half, half), (-half, half)];
            ReadOnlySpan<bool> leading = [move.Y < 0, move.X > 0, move.Y > 0, move.X < 0];
            for ( var corner = 0; corner < offsets.Length; corner++ )
            {
                var offset = new Vector2( offsets[corner].X, offsets[corner].Y );
                var before = leading[(corner + offsets.Length - 1) % offsets.Length];
                var after = leading[corner];
                var first = before ? sweep.End : sweep.Start;
                corners[count++] = toLocal.Transform( first + offset );
                if ( before != after )
                {
                    corners[count++] = toLocal.Transform( (after ? sweep.End : sweep.Start) + offset );
                }
            }

            _corners = corners;
            _count = count;
            _center = Center( corners, count );
            _extent = Extent( corners, count );
            _maximumStrokeRadius = maximumStrokeRadius;
        }

        public bool Reaches( Rect2 bounds )
        {
            var reach = _maximumStrokeRadius;

            return bounds.Left - reach <= _extent.Right && bounds.Right + reach >= _extent.Left && bounds.Top - reach <= _extent.Bottom &&
                   bounds.Bottom + reach >= _extent.Top;
        }

        /// <summary>
        /// Within its stroke radius of the swept square is inside it or near an edge, and both are one stretch of the segment, as the
        /// distance to a convex shape less a radius that changes linearly is convex along it.
        /// </summary>
        public bool Erases( TaperedSegment segment, out double from, out double to )
        {
            var low = double.PositiveInfinity;
            var high = double.NegativeInfinity;
            Inside( segment, ref low, ref high );
            for ( var corner = 0; corner < _count; corner++ )
            {
                var edge = new Capsule( _corners[corner], _corners[(corner + 1) % _count], 0, _maximumStrokeRadius );
                if ( edge.Erases( segment, out var first, out var last ) )
                {
                    low = Math.Min( low, first );
                    high = Math.Max( high, last );
                }
            }

            from = Math.Max( low, 0 );
            to = Math.Min( high, 1 );

            return to - from > MinimumErasedParameter;
        }

        /// <summary>Where the segment's centerline is inside the swept square: on the inner side of every edge with a length.</summary>
        private void Inside( TaperedSegment segment, ref double low, ref double high )
        {
            var insideLow = 0.0;
            var insideHigh = 1.0;
            var bounded = false;
            for ( var corner = 0; corner < _count; corner++ )
            {
                var a = _corners[corner];
                var b = _corners[(corner + 1) % _count];
                var side = Math.Sign( Cross( a, b, _center ) );
                if ( side == 0 )
                {
                    continue;
                }

                bounded = true;
                var start = side * Cross( a, b, segment.Start );
                var end = side * Cross( a, b, segment.End );
                if ( !Limit( -start, start - end, ref insideLow, ref insideHigh ) )
                {
                    return;
                }
            }

            if ( !bounded )
            {
                return;
            }

            low = Math.Min( low, insideLow );
            high = Math.Max( high, insideHigh );
        }

        /// <summary>Twice the signed area of the triangle a, b, p: which side of the line through a and b the point is on.</summary>
        private static double Cross( Point2 a, Point2 b, Point2 p ) =>
            (( double ) b.X - a.X) * (( double ) p.Y - a.Y) - (( double ) b.Y - a.Y) * (( double ) p.X - a.X);

        private static Point2 Center( SquareCorners corners, int count )
        {
            var x = 0.0;
            var y = 0.0;
            for ( var corner = 0; corner < count; corner++ )
            {
                x += corners[corner].X;
                y += corners[corner].Y;
            }

            return new( ( float ) (x / count), ( float ) (y / count) );
        }

        private static Rect2 Extent( SquareCorners corners, int count )
        {
            var left = corners[0].X;
            var top = corners[0].Y;
            var right = left;
            var bottom = top;
            for ( var corner = 1; corner < count; corner++ )
            {
                left = MathF.Min( left, corners[corner].X );
                top = MathF.Min( top, corners[corner].Y );
                right = MathF.Max( right, corners[corner].X );
                bottom = MathF.Max( bottom, corners[corner].Y );
            }

            return new( left, top, right, bottom );
        }
    }
}
