using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every state of the tour's run against every event. An idle tour starts by itself; a replay runs it over from a new baseline whatever
/// it was; hints turned off stop only a tour that started by itself; a finish stops any; a start while running changes nothing.
/// </summary>
public sealed class TourRunTests
{
    public static TheoryData<string, string, string> Transitions => new( )
    {
        { Idle, Started, AutoFromNow },
        { Idle, Replayed, ReplayedFromNow },
        { Idle, HintsOff, Idle },
        { Idle, Finish, Idle },
        { Auto, Started, Auto },
        { Auto, Replayed, ReplayedFromNow },
        { Auto, HintsOff, Idle },
        { Auto, Finish, Idle },
        { ReplayedRun, Started, ReplayedRun },
        { ReplayedRun, Replayed, ReplayedFromNow },
        { ReplayedRun, HintsOff, ReplayedRun },
        { ReplayedRun, Finish, Idle }
    };

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachRunAnswersEachEventAsTheTableSays( string run, string change, string expected )
    {
        var after = Run( run )
            .After( Event( change ) );

        Assert.Equal( Run( expected ), after );
    }

    private const string Idle = "idle";

    private const string Auto = "started by itself earlier";

    private const string ReplayedRun = "replayed earlier";

    private const string AutoFromNow = "started by itself now";

    private const string ReplayedFromNow = "replayed now";

    private const string Started = "started";

    private const string Replayed = "replayed";

    private const string HintsOff = "hints off";

    private const string Finish = "finish";

    private static readonly TourBaseline Earlier = new( ImmutableDictionary<Tool, Style>.Empty, 12, 0.5f, new( 0, 0, 0 ) );

    private static readonly TourBaseline Now = Earlier with { TextSize = 20 };

    private static TourRun Run( string name ) => name switch
    {
        Idle => TourRun.Idle,
        Auto => new RunningTour( Earlier, Replayed: false ),
        ReplayedRun => new RunningTour( Earlier, Replayed: true ),
        AutoFromNow => new RunningTour( Now, Replayed: false ),
        _ => new RunningTour( Now, Replayed: true )
    };

    private static TourEvent Event( string name ) => name switch
    {
        Started => new TourEvent.Started( Now ),
        Replayed => new TourEvent.Replayed( Now ),
        HintsOff => TourEvent.HintsOff,
        _ => TourEvent.Finish
    };
}
