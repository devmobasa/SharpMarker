namespace SharpMarker.Foundation;

/// <summary>
/// How long to wait before trying again after a failure: <see cref="First"/> the first time, then twice the last wait, never more than
/// <see cref="Most"/>. A value with no clock of its own, so a pure state can keep its last wait and ask for the next. The arithmetic is in
/// whole ticks, so no wait is rounded or overflows. <c>default</c> is no policy at all, and asking it for a wait throws.
/// </summary>
public readonly record struct Backoff
{
    /// <summary>Each wait is this many times the one before it.</summary>
    private const int Growth = 2;

    public Backoff( TimeSpan first, TimeSpan most )
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual( first, TimeSpan.Zero );
        ArgumentOutOfRangeException.ThrowIfLessThan( most, first );

        First = first;
        Most = most;
    }

    /// <summary>The wait after the first failure.</summary>
    public TimeSpan First { get; }

    /// <summary>The longest wait.</summary>
    public TimeSpan Most { get; }

    /// <summary>
    /// The wait after one of <paramref name="previous"/>: twice as long, at least <see cref="First"/> and at most <see cref="Most"/>. No wait
    /// before, or a negative one, counts as none, so the answer is <see cref="First"/>.
    /// </summary>
    public TimeSpan After( TimeSpan previous )
    {
        if ( First <= TimeSpan.Zero )
        {
            throw new InvalidOperationException( "An empty Backoff was used." );
        }

        if ( previous <= TimeSpan.Zero )
        {
            return First;
        }

        if ( previous.Ticks > Most.Ticks / Growth )
        {
            return Most;
        }

        var doubled = TimeSpan.FromTicks( previous.Ticks * Growth );

        return doubled < First ? First : doubled;
    }
}
