namespace SharpMarker.Domain.Kinds;

public static partial class StrokeErasing
{
    /// <summary>Erased parameter intervals no longer than this are touches, not cuts.</summary>
    private const double MinimumErasedParameter = 1e-9;

    /// <summary>What a brush sweep in local space answers: whether it can reach ink within some bounds, and which stretch of a segment it erases.</summary>
    private interface IEraserBrush
    {
        bool Reaches( Rect2 bounds );

        bool Erases( TaperedSegment segment, out double from, out double to );
    }

    /// <summary>Clips an interval to start + rate*t &lt;= 0.</summary>
    private static bool Limit( double start, double rate, ref double low, ref double high )
    {
        if ( rate == 0 )
        {
            return start <= 0;
        }

        var boundary = -start / rate;
        if ( rate > 0 )
        {
            high = Math.Min( high, boundary );
        }
        else
        {
            low = Math.Max( low, boundary );
        }

        return low <= high;
    }

    /// <summary>The round brush's sweep in local space. Its reach grows linearly with each segment's pressure radius.</summary>
    private readonly struct Capsule( Point2 start, Point2 end, double radius, double maximumStrokeRadius ) : IEraserBrush
    {
        public bool Reaches( Rect2 bounds )
        {
            var reach = radius + maximumStrokeRadius;

            return bounds.Left - reach <= Math.Max( start.X, end.X ) && bounds.Right + reach >= Math.Min( start.X, end.X ) &&
                   bounds.Top - reach <= Math.Max( start.Y, end.Y ) && bounds.Bottom + reach >= Math.Min( start.Y, end.Y );
        }

        public bool Erases( TaperedSegment segment, out double from, out double to )
        {
            var low = double.PositiveInfinity;
            var high = double.NegativeInfinity;
            Disk( start, segment, ref low, ref high );
            if ( start != end )
            {
                Disk( end, segment, ref low, ref high );
                Band( segment, ref low, ref high );
            }

            from = Math.Max( low, 0 );
            to = Math.Min( high, 1 );

            return to - from > MinimumErasedParameter;
        }

        private void Disk( Point2 center, TaperedSegment segment, ref double low, ref double high )
        {
            var dx = ( double ) segment.End.X - segment.Start.X;
            var dy = ( double ) segment.End.Y - segment.Start.Y;
            var fx = ( double ) segment.Start.X - center.X;
            var fy = ( double ) segment.Start.Y - center.Y;
            var reach = radius + segment.StartRadius;
            var change = ( double ) segment.EndRadius - segment.StartRadius;
            var quadratic = dx * dx + dy * dy - change * change;
            var half = fx * dx + fy * dy - reach * change;
            var outside = fx * fx + fy * fy - reach * reach;
            if ( DiskInterval( quadratic, half, outside, out var first, out var last ) )
            {
                low = Math.Min( low, first );
                high = Math.Max( high, last );
            }
        }

        /// <summary>On [0,1] the radius is nonnegative, so the disc's intersection is one interval even for a concave quadratic.</summary>
        private static bool DiskInterval( double quadratic, double half, double outside, out double low, out double high )
        {
            low = 0;
            high = 1;
            var endOutside = quadratic + 2 * half + outside;
            if ( outside <= 0 && endOutside <= 0 )
            {
                return true;
            }

            if ( quadratic == 0 )
            {
                return Limit( outside, 2 * half, ref low, ref high );
            }

            var discriminant = half * half - quadratic * outside;
            if ( discriminant < 0 || quadratic < 0 && outside > 0 && endOutside > 0 )
            {
                return false;
            }

            // Stable roots avoid subtracting nearly equal numbers at a very thin or nearly linear end.
            var root = -half - Math.CopySign( Math.Sqrt( discriminant ), half );
            var first = root / quadratic;
            var second = root == 0 ? 0 : outside / root;
            var minimum = Math.Min( first, second );
            var maximum = Math.Max( first, second );
            if ( quadratic > 0 )
            {
                low = Math.Max( 0, minimum );
                high = Math.Min( 1, maximum );
            }
            else if ( outside <= 0 )
            {
                high = Math.Min( 1, minimum );
            }
            else
            {
                low = Math.Max( 0, maximum );
            }

            return low <= high;
        }

        /// <summary>Between the brush discs: the longitudinal slab and two tapered crosswise half-planes.</summary>
        private void Band( TaperedSegment segment, ref double low, ref double high )
        {
            var bx = ( double ) end.X - start.X;
            var by = ( double ) end.Y - start.Y;
            var length = Math.Sqrt( bx * bx + by * by );
            var ux = bx / length;
            var uy = by / length;
            var fx = ( double ) segment.Start.X - start.X;
            var fy = ( double ) segment.Start.Y - start.Y;
            var dx = ( double ) segment.End.X - segment.Start.X;
            var dy = ( double ) segment.End.Y - segment.Start.Y;
            var along = fx * ux + fy * uy;
            var alongRate = dx * ux + dy * uy;
            var across = fy * ux - fx * uy;
            var acrossRate = dy * ux - dx * uy;
            var reach = radius + segment.StartRadius;
            var change = ( double ) segment.EndRadius - segment.StartRadius;
            var bandLow = 0.0;
            var bandHigh = 1.0;
            if ( !Limit( -along, -alongRate, ref bandLow, ref bandHigh ) ||
                 !Limit( along - length, alongRate, ref bandLow, ref bandHigh ) ||
                 !Limit( across - reach, acrossRate - change, ref bandLow, ref bandHigh ) ||
                 !Limit( -across - reach, -acrossRate - change, ref bandLow, ref bandHigh ) )
            {
                return;
            }

            low = Math.Min( low, bandLow );
            high = Math.Max( high, bandHigh );
        }
    }
}
