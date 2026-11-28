using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

public sealed record PointerMotion( double Time, double X, double Y );

public sealed record TraceRectangle( long Left, long Top, long Right, long Bottom );

public static class TraceStatistics
{
    public static double Median( IEnumerable<double> samples )
    {
        var values = samples
            .Order( )
            .ToArray( );

        if ( values.Length == 0 )
        {
            throw new ArgumentException( "Median requires at least one sample.", nameof( samples ) );
        }

        var middle = values.Length / 2;

        return values.Length % 2 == 0 ? (values[middle - 1] + values[middle]) / 2 : values[middle];
    }

    /// <summary>Round the exact binary value, preserving Python's ties-to-even receipt semantics.</summary>
    public static double Rounded( double value, int digits )
    {
        if ( !double.IsFinite( value ) || digits is < 0 or > 8 )
        {
            throw new ArgumentOutOfRangeException( nameof( value ), "Receipt rounding requires finite values and 0–8 digits." );
        }

        var bits = BitConverter.DoubleToUInt64Bits( Math.Abs( value ) );
        var encodedExponent = ( int ) ((bits >> 52) & 2047);
        var mantissa = bits & ((1UL << 52) - 1);
        var exponent = encodedExponent == 0 ? -1074 : encodedExponent - 1023 - 52;
        if ( encodedExponent != 0 )
        {
            mantissa |= 1UL << 52;
        }

        var numerator = new BigInteger( mantissa ) * BigInteger.Pow( 10, digits );
        var denominator = BigInteger.One;
        if ( exponent >= 0 )
        {
            numerator <<= exponent;
        }
        else
        {
            denominator <<= -exponent;
        }

        var quotient = BigInteger.DivRem( numerator, denominator, out var remainder );
        var comparison = (remainder * 2).CompareTo( denominator );
        if ( comparison > 0 || (comparison == 0 && !quotient.IsEven) )
        {
            quotient++;
        }

        var decimalDigits = quotient
            .ToString( CultureInfo.InvariantCulture )
            .PadLeft( digits + 1, '0' );

        var text = digits == 0 ? decimalDigits : decimalDigits.Insert( decimalDigits.Length - digits, ConfigTokens.StorageNames.CurrentDirectory );

        return Math.CopySign( double.Parse( text, CultureInfo.InvariantCulture ), value );
    }

    public static JsonObject Timing( IEnumerable<double> samples, double? framePeriod = null )
    {
        var values = samples
            .Order( )
            .ToArray( );

        var result = new JsonObject
        {
            [PropertyNames.Samples] = values.Length,
            [LocalNames.P50Ms] = values.Length == 0 ? null : Rounded( Median( values ), 4 ),
            [ProtocolNames.P95Ms] = values.Length == 0 ? null : Rounded( values[( int ) Math.Ceiling( values.Length * .95 ) - 1], 4 ),
            [ProtocolNames.MaxMs] = values.Length == 0 ? null : Rounded( values[^1], 4 )
        };

        if ( framePeriod is not null )
        {
            result[LocalNames.Over15FramePeriods] = values.Count( value => value > 1.5 * framePeriod.Value );
        }

        return result;
    }

    public static IEnumerable<double> Intervals( IReadOnlyList<double> events ) =>
        events
            .Skip( 1 )
            .Select( ( value, index ) => (value - events[index]) * 1000 );

    public static IReadOnlyList<double> Slots( IReadOnlyList<double> callbacks, double end, double period )
    {
        if ( !double.IsFinite( period ) || period <= 0 || !double.IsFinite( end ) )
        {
            throw new ArgumentOutOfRangeException( nameof( period ), "Vblank slots require a finite positive period and finite end." );
        }

        var slots = callbacks
            .Take( 1 )
            .ToList( );

        for ( var index = 1; index < callbacks.Count; index++ )
        {
            var first = callbacks[index - 1];
            var last = callbacks[index];
            var steps = Math.Max( 1, ( int ) Math.Round( (last - first) / period, MidpointRounding.ToEven ) );
            for ( var step = 1; step <= steps; step++ )
            {
                slots.Add( first + (last - first) * step / steps );
            }
        }

        if ( slots.Count > 0 )
        {
            for ( var boundary = slots[^1] + period; boundary <= end; boundary += period )
            {
                slots.Add( boundary );
            }
        }

        return slots;
    }

    public static JsonObject InputCadence( IReadOnlyList<PointerMotion> motions, IReadOnlyList<double> commits, IReadOnlyList<double> callbacks, double start,
        double end, double framePeriod )
    {
        var changed = new List<double>( );
        PointerMotion? previous = null;
        foreach ( var motion in motions )
        {
            if ( (previous is null || motion.X != previous.X || motion.Y != previous.Y) && motion.Time >= start && motion.Time <= end )
            {
                changed.Add( motion.Time );
            }

            previous = motion;
        }

        var slots = Slots( callbacks, end, framePeriod / 1000 );
        var idle = 0;
        var missed = 0;
        var prior = start;
        var pending = false;
        foreach ( var boundary in slots )
        {
            if ( boundary < start || boundary > end )
            {
                continue;
            }

            var (eligible, landed, remainder) = Submission( changed, commits, prior, boundary, pending );
            pending = remainder;
            if ( !eligible )
            {
                idle++;
            }
            else if ( !landed )
            {
                missed++;
            }

            prior = boundary;
        }

        return new( )
        {
            [ProtocolNames.MissedVblanks] = missed,
            [ProtocolNames.IdleVblanks] = idle,
            [LocalNames.ChangedInputEvents] = changed.Count,
            [LocalNames.VblankSlots] = slots.Count
        };
    }

    internal static (bool Eligible, bool Landed, bool Pending) Submission( IReadOnlyList<double> changes, IReadOnlyList<double> commits, double prior,
        double boundary, bool pending )
    {
        var events = changes
            .Where( when => prior <= when && when < boundary )
            .Select( when => (Time: when, Input: true) )
            .Concat( commits
                .Where( when => prior <= when && when < boundary )
                .Select( when => (Time: when, Input: false) ) )
            .OrderBy( item => item.Time )
            .ThenBy( item => item.Input );

        var eligible = pending;
        var landed = false;
        foreach ( var item in events )
        {
            if ( item.Input )
            {
                pending = true;
                eligible = true;
            }
            else if ( pending )
            {
                landed = true;
                pending = false;
            }
        }

        return (eligible, landed, pending);
    }

    public static long UnionArea( IReadOnlyList<TraceRectangle> rectangles )
    {
        var edges = rectangles
            .SelectMany( rectangle => new[] { rectangle.Left, rectangle.Right } )
            .Distinct( )
            .Order( )
            .ToArray( );

        long area = 0;
        for ( var index = 1; index < edges.Length; index++ )
        {
            var left = edges[index - 1];
            var right = edges[index];
            var spans = rectangles
                .Where( rectangle => rectangle.Left < right && rectangle.Right > left && rectangle.Top < rectangle.Bottom )
                .OrderBy( rectangle => rectangle.Top )
                .ThenBy( rectangle => rectangle.Bottom );

            long covered = 0;
            long? bottom = null;
            foreach ( var span in spans )
            {
                if ( bottom is null || span.Top > bottom.Value )
                {
                    covered += span.Bottom - span.Top;
                    bottom = span.Bottom;
                }
                else if ( span.Bottom > bottom.Value )
                {
                    covered += span.Bottom - bottom.Value;
                    bottom = span.Bottom;
                }
            }

            area += (right - left) * covered;
        }

        return area;
    }
}

file static class LocalNames
{
    internal const string ChangedInputEvents = "changed_input_events";

    internal const string Over15FramePeriods = "over_1_5_frame_periods";

    internal const string P50Ms = "p50_ms";

    internal const string VblankSlots = "vblank_slots";
}
