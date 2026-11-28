namespace SharpMarker.Platform.Wayland;

/// <summary>
/// How long the owner loop's poll waits: <paramref name="Milliseconds"/>, rounded up so the loop never wakes before a deadline, or -1
/// until something happens; or, for a render held for the monitor's refresh whose moment comes sooner, exactly
/// <paramref name="Nanoseconds"/>, which the poll then waits instead (see <see cref="RenderDeadline"/>).
/// </summary>
internal readonly record struct PollWait( int Milliseconds, long? Nanoseconds = null )
{
    private const long NanosecondsPerMillisecond = 1_000_000;

    /// <summary>The loop has something to do now.</summary>
    internal static PollWait Immediately => new( 0 );

    /// <summary>Until <paramref name="delay"/> in whole milliseconds rounded up; without one, until something happens.</summary>
    internal static PollWait Until( TimeSpan? delay ) =>
        new( delay is { } due ? ( int ) Math.Clamp( Math.Ceiling( due.TotalMilliseconds ), 0, int.MaxValue ) : -1 );

    /// <summary>This wait, or exactly <paramref name="nanoseconds"/> when that ends sooner.</summary>
    internal PollWait Sooner( long nanoseconds )
    {
        ArgumentOutOfRangeException.ThrowIfNegative( nanoseconds );

        if ( Milliseconds >= 0 && Milliseconds * NanosecondsPerMillisecond <= nanoseconds )
        {
            return this;
        }

        var milliseconds = ( int ) ((nanoseconds + NanosecondsPerMillisecond - 1) / NanosecondsPerMillisecond);

        return new( milliseconds, nanoseconds );
    }
}
