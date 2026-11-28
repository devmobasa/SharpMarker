namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>One monotonic clock for input and owner deadlines, including the next poll timeout.</summary>
public sealed class InteractionClock( TimeProvider time )
{
    public DateTimeOffset UtcNow => time.GetUtcNow( );

    public long Timestamp => time.GetTimestamp( );

    public TimeSpan Elapsed( long start, long end ) => time.GetElapsedTime( start, end );

    public long After( TimeSpan delay ) => After( Timestamp, delay );

    /// <summary>The timestamp <paramref name="delay"/> after <paramref name="start"/>, for a schedule kept from a fixed start.</summary>
    public long After( long start, TimeSpan delay )
    {
        ArgumentOutOfRangeException.ThrowIfNegative( delay.Ticks, nameof( delay ) );
        var ticks = (( Int128 ) delay.Ticks * time.TimestampFrequency + TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond;
        var deadline = start + ticks;

        return deadline >= long.MaxValue ? long.MaxValue : ( long ) deadline;
    }

    /// <summary>Null means no scheduled wake; expired deadlines return zero without entering a wait.</summary>
    public TimeSpan? NextDelay( IEnumerable<long?> deadlines )
    {
        long? earliest = null;
        foreach ( var deadline in deadlines )
        {
            if ( deadline is { } value && (earliest is null || value < earliest.Value) )
            {
                earliest = value;
            }
        }

        return DelayUntil( earliest );
    }

    internal TimeSpan? DelayUntil( long? deadline )
    {
        if ( deadline is not { } next )
        {
            return null;
        }

        var now = Timestamp;
        if ( next <= now )
        {
            return TimeSpan.Zero;
        }

        var ticks = ((next - ( Int128 ) now) * TimeSpan.TicksPerSecond + time.TimestampFrequency - 1) / time.TimestampFrequency;

        return TimeSpan.FromTicks( ticks >= long.MaxValue ? long.MaxValue : ( long ) ticks );
    }

    internal static void IncludeDeadline( ref long? earliest, long? deadline )
    {
        if ( deadline is { } next && (earliest is null || next < earliest.Value) )
        {
            earliest = next;
        }
    }
}
