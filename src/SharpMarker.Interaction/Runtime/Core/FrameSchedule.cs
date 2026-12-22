namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>
/// When an animation that started at a fixed moment next wants to wake. The owner loop sends a tick only once the earliest deadline
/// is due, so a deadline worked out afresh from the time it is asked would always be ahead of it, and the animation would wait for
/// input. This one stays put until a tick reaches it; its owner then chooses the next. An owner whose first frame took long to make may start
/// it later, by that time.
/// </summary>
internal sealed class FrameSchedule
{
    /// <summary>The step between frames while something moves.</summary>
    internal const double FrameMs = 16;

    private readonly InteractionClock _clock;

    private long _start;

    internal FrameSchedule( InteractionClock clock, long start, double firstMs )
    {
        _clock = clock;
        _start = start;
        WakeAt( firstMs );
    }

    internal long? Due { get; private set; }

    internal double Elapsed( long now ) => _clock.Elapsed( _start, now ).TotalMilliseconds;

    /// <summary>Whether a tick at <paramref name="now"/> has reached the due wake, so that its owner should choose the next.</summary>
    internal bool Reached( long now ) => Due is { } due && now >= due;

    /// <summary>The next wake, <paramref name="ms"/> after the start, or none.</summary>
    internal void WakeAt( double? ms ) => Due = ms is { } at ? _clock.After( _start, TimeSpan.FromMilliseconds( at ) ) : null;

    /// <summary>Starts the animation later by <paramref name="timestamps"/>, the clock's own units, and its next wake with it.</summary>
    internal void StartLater( long timestamps )
    {
        _start += timestamps;
        Due += timestamps;
    }

    /// <summary>The next step of <paramref name="step"/> ms after <paramref name="elapsed"/>, but no later than <paramref name="end"/>.</summary>
    internal static double NextFrame( double elapsed, double end, double step = FrameMs ) => Math.Min( (Math.Floor( elapsed / step ) + 1) * step, end );
}
