namespace SharpMarker.Configurator;

/// <summary>Where a spotlight is in its life.</summary>
internal enum SpotlightPhase
{
    /// <summary>No spotlight shows: it never started, ran its course, or input ended it.</summary>
    Ended,

    /// <summary>The spotlight arrives: the dim and the raised row fade in.</summary>
    Shown,

    /// <summary>The spotlight holds at full strength.</summary>
    Holding,

    /// <summary>The dim and the raised row fade back to the normal page.</summary>
    Fading,

    /// <summary>With reduced motion: a still outline on the row, without the dim, until the next input ends it.</summary>
    Still
}

/// <summary>
/// The spotlight's timing, with no UI: a short arrival, a hold of about 1.2 s and a fade of about 400 ms, all measured from the reveal.
/// With reduced motion nothing moves: the row keeps a still outline until input ends it.
/// </summary>
internal static class SpotlightTimeline
{
    private const int ArrivalMilliseconds = 120;

    private const int HoldMilliseconds = 1200;

    private const int FadeMilliseconds = 400;

    private const double Full = 1;

    private const double None = 0;

    internal static readonly TimeSpan Arrival = TimeSpan.FromMilliseconds( ArrivalMilliseconds );

    internal static readonly TimeSpan Hold = TimeSpan.FromMilliseconds( HoldMilliseconds );

    internal static readonly TimeSpan Fade = TimeSpan.FromMilliseconds( FadeMilliseconds );

    /// <summary>The time from the reveal to the end of the fade.</summary>
    internal static readonly TimeSpan Length = Arrival + Hold + Fade;

    /// <summary>The phase <paramref name="elapsed"/> after the reveal.</summary>
    internal static SpotlightPhase Phase( TimeSpan elapsed, bool reducedMotion )
    {
        if ( reducedMotion )
        {
            return SpotlightPhase.Still;
        }

        if ( elapsed < Arrival )
        {
            return SpotlightPhase.Shown;
        }

        if ( elapsed < Arrival + Hold )
        {
            return SpotlightPhase.Holding;
        }

        return elapsed < Length ? SpotlightPhase.Fading : SpotlightPhase.Ended;
    }

    /// <summary>How strongly the spotlight shows <paramref name="elapsed"/> after the reveal, from 0 (not at all) to 1 (fully).</summary>
    internal static double Strength( TimeSpan elapsed, bool reducedMotion ) => Phase( elapsed, reducedMotion ) switch
    {
        SpotlightPhase.Shown => Ease( elapsed / Arrival ),
        SpotlightPhase.Holding or SpotlightPhase.Still => Full,
        SpotlightPhase.Fading => Full - Ease( (elapsed - Arrival - Hold) / Fade ),
        _ => None
    };

    /// <summary>Smoothstep: starts and ends gently, so neither the arrival nor the fade snaps.</summary>
    private static double Ease( double progress ) => progress * progress * (3 - 2 * progress);
}
