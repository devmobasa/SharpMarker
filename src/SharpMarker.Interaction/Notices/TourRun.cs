using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Notices;

/// <summary>
/// The tools' styles, the text size, the redaction strength and the next note's colour when the tour started, which a colour or size
/// change departs from.
/// </summary>
internal sealed record TourBaseline( ImmutableDictionary<Tool, Style> Styles, float TextSize, float Strength, Rgba NoteColor );

/// <summary>
/// Whether the tour runs: idle, or running from its baseline, started by itself or replayed. Where it has got to is the saved state's.
/// Hints turned off stop a tour that started by itself, which the saved state keeps pending for when they are back; a replayed one runs
/// regardless. <see cref="After"/> is its only transition: a start while running, a finish while idle and any other pair it does not name
/// leave the run as it is.
/// </summary>
internal abstract record TourRun
{
    internal static readonly TourRun Idle = new IdleTour( );

    internal TourRun After( TourEvent change ) => (this, change) switch
    {
        (IdleTour, TourEvent.Started started ) => new RunningTour( started.Baseline, Replayed: false ),
        (_, TourEvent.Replayed replayed ) => new RunningTour( replayed.Baseline, Replayed: true ),
        (RunningTour { Replayed: false }, TourEvent.HintsTurnedOff ) => Idle,
        (RunningTour, TourEvent.Finished ) => Idle,
        _ => this
    };

    private sealed record IdleTour : TourRun;
}

/// <summary>The tour runs from <see cref="Started"/>; <see cref="Replayed"/> when Replay the tour ran it, which hints do not govern.</summary>
internal sealed record RunningTour( TourBaseline Started, bool Replayed ) : TourRun;

/// <summary>What happens to the tour's run.</summary>
internal abstract record TourEvent
{
    internal static readonly TourEvent HintsOff = new HintsTurnedOff( );

    internal static readonly TourEvent Finish = new Finished( );

    /// <summary>A pending tour started by itself, from <see cref="Baseline"/>.</summary>
    internal sealed record Started( TourBaseline Baseline ) : TourEvent;

    /// <summary>Replay the tour started it over, from <see cref="Baseline"/>.</summary>
    internal sealed record Replayed( TourBaseline Baseline ) : TourEvent;

    /// <summary>A reload turned the onboarding hints off.</summary>
    internal sealed record HintsTurnedOff : TourEvent;

    /// <summary>The tour was completed or skipped.</summary>
    internal sealed record Finished : TourEvent;
}
