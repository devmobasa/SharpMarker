using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every state of what plays against every event: a one-way playback or a replay starts only from Idle, a step moves a one-way playback
/// on and nothing else, and a stop ends either; one-way playback and an open replay never hold together.
/// </summary>
public sealed class PlaybackStateTests
{
    private static readonly SceneId Page = SceneId.New( );

    private static readonly HistoryPlayback Started = new( "undo_all_delayed", Page, 10, 0, 3 );

    private static readonly HistoryPlayback Further = Started with { Done = 1, Due = 20 };

    private static readonly ReplayPlayer Player = NewPlayer( );

    public static TheoryData<string, string, string> Transitions => new( )
    {
        { Idle, Began, OneWay },
        { Idle, Opened, Replaying },
        { Idle, Stepped, Idle },
        { Idle, Stopped, Idle },
        { OneWay, Began, OneWay },
        { OneWay, Opened, OneWay },
        { OneWay, Stepped, Stepped },
        { OneWay, Stopped, Idle },
        { Replaying, Began, Replaying },
        { Replaying, Opened, Replaying },
        { Replaying, Stepped, Replaying },
        { Replaying, Stopped, Idle }
    };

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachStateAnswersEachEventAsTheTableSays( string state, string change, string expected )
    {
        var after = State( state )
            .After( Event( change ) );

        Assert.Equal( expected, Name( after ) );
    }

    [Fact]
    public void AOneWayPlaybackStartsAtItsFirstStepAndAReplayKeepsItsPlayer( )
    {
        Assert.Same( Started, State( Idle ).After( Event( Began ) ) );
        Assert.Same( Player, Assert.IsType<ReplayPlayback>( State( Idle ).After( Event( Opened ) ) ).Player );
    }

    private const string Idle = "idle";

    private const string OneWay = "one-way";

    private const string Replaying = "replaying";

    private const string Began = "began";

    private const string Opened = "opened";

    private const string Stepped = "stepped";

    private const string Stopped = "stopped";

    private static PlaybackState State( string name ) => name switch
    {
        Idle => PlaybackState.Idle,
        OneWay => Started,
        _ => new ReplayPlayback( Player )
    };

    private static PlaybackEvent Event( string name ) => name switch
    {
        Began => new PlaybackEvent.Began( Started ),
        Opened => new PlaybackEvent.Opened( Player ),
        Stepped => new PlaybackEvent.Stepped( Further ),
        _ => PlaybackEvent.Stop
    };

    /// <summary>The table's name for a state: a one-way playback that moved on to its next step is "stepped".</summary>
    private static string Name( PlaybackState state ) => state switch
    {
        HistoryPlayback playback when ReferenceEquals( playback, Further ) => Stepped,
        HistoryPlayback => OneWay,
        ReplayPlayback => Replaying,
        _ => Idle
    };

    private static ReplayPlayer NewPlayer( )
    {
        var scene = Scene.CreateFirstPage( );
        var timeline = new ReplayTimeline( [scene, scene], [null, null], null, null );
        var settings = new ReplaySettings( TimeSpan.FromMilliseconds( 100 ), ReplayPacing.EvenSteps, 10, 1, false, ReplayPageTransition.HardCut );

        return new( new InteractionClock( new ManualTimeProvider( ) ), timeline, ReplayScope.Page, ReplayFormat.Mp4, ReplaySpeed.Normal, settings );
    }
}
