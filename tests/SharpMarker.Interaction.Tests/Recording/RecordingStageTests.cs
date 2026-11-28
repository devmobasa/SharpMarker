namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every stage of a screen recording against every event. A start is admitted only while idle; a recorder that ends during its start is
/// kept with that start, and one that ends while it runs stops it; only a start goes on to run, only a running recording stops, and only an
/// idle one recovers or waits for a start given up on; the end of that wait leaves only its own stage; and whatever records, an end
/// leaves it idle. A recorder of another recording changes nothing.
/// </summary>
public sealed class RecordingStageTests
{
    public static TheoryData<string, string, string> Transitions => new( )
    {
        { Idle, Started, Starting },
        { Idle, EndedThis, Idle },
        { Idle, EndedOther, Idle },
        { Idle, FirstFrame, Idle },
        { Idle, Stop, Idle },
        { Idle, Recover, FinishingRecover },
        { Idle, Abandon, FinishingAbandon },
        { Idle, AbandonEnded, Idle },
        { Idle, Over, Idle },
        { Starting, Started, Starting },
        { Starting, EndedThis, StartingEnded },
        { Starting, EndedOther, Starting },
        { Starting, FirstFrame, Running },
        { Starting, Stop, Starting },
        { Starting, Recover, Starting },
        { Starting, Abandon, Starting },
        { Starting, AbandonEnded, Starting },
        { Starting, Over, Idle },
        { StartingEnded, Started, StartingEnded },
        { StartingEnded, EndedThis, StartingEnded },
        { StartingEnded, EndedOther, StartingEnded },
        { StartingEnded, FirstFrame, Running },
        { StartingEnded, Stop, StartingEnded },
        { StartingEnded, Recover, StartingEnded },
        { StartingEnded, Abandon, StartingEnded },
        { StartingEnded, AbandonEnded, StartingEnded },
        { StartingEnded, Over, Idle },
        { Running, Started, Running },
        { Running, EndedThis, FinishingStop },
        { Running, EndedOther, Running },
        { Running, FirstFrame, Running },
        { Running, Stop, FinishingStop },
        { Running, Recover, Running },
        { Running, Abandon, Running },
        { Running, AbandonEnded, Running },
        { Running, Over, Idle },
        { FinishingStop, Started, FinishingStop },
        { FinishingStop, EndedThis, FinishingStop },
        { FinishingStop, EndedOther, FinishingStop },
        { FinishingStop, FirstFrame, FinishingStop },
        { FinishingStop, Stop, FinishingStop },
        { FinishingStop, Recover, FinishingStop },
        { FinishingStop, Abandon, FinishingStop },
        { FinishingStop, AbandonEnded, FinishingStop },
        { FinishingStop, Over, Idle },
        { FinishingRecover, Started, FinishingRecover },
        { FinishingRecover, EndedThis, FinishingRecover },
        { FinishingRecover, EndedOther, FinishingRecover },
        { FinishingRecover, FirstFrame, FinishingRecover },
        { FinishingRecover, Stop, FinishingRecover },
        { FinishingRecover, Recover, FinishingRecover },
        { FinishingRecover, Abandon, FinishingRecover },
        { FinishingRecover, AbandonEnded, FinishingRecover },
        { FinishingRecover, Over, Idle },
        { FinishingAbandon, Started, FinishingAbandon },
        { FinishingAbandon, EndedThis, FinishingAbandon },
        { FinishingAbandon, EndedOther, FinishingAbandon },
        { FinishingAbandon, FirstFrame, FinishingAbandon },
        { FinishingAbandon, Stop, FinishingAbandon },
        { FinishingAbandon, Recover, FinishingAbandon },
        { FinishingAbandon, Abandon, FinishingAbandon },
        { FinishingAbandon, AbandonEnded, Idle },
        { FinishingAbandon, Over, Idle }
    };

    /// <summary>Each stage reads as its phase, and hides the chrome from the start through the save of a stop only.</summary>
    public static TheoryData<string, string, bool> Readings => new( )
    {
        { Idle, nameof( RecordingPhase.Idle ), false },
        { Starting, nameof( RecordingPhase.Starting ), true },
        { StartingEnded, nameof( RecordingPhase.Starting ), true },
        { Running, nameof( RecordingPhase.Recording ), true },
        { FinishingStop, nameof( RecordingPhase.Finishing ), true },
        { FinishingRecover, nameof( RecordingPhase.Finishing ), false },
        { FinishingAbandon, nameof( RecordingPhase.Finishing ), false }
    };

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachStageAnswersEachEventAsTheTableSays( string stage, string change, string expected )
    {
        var after = Stage( stage )
            .After( Event( change ) );

        Assert.Equal( Stage( expected ), after );
    }

    [Theory]
    [MemberData( nameof( Readings ) )]
    public void EachStageReadsAsItsPhaseAndHidesTheChromeAsTheTableSays( string stage, string phase, bool hides )
    {
        Assert.Equal( Enum.Parse<RecordingPhase>( phase ), Stage( stage ).Phase );
        Assert.Equal( hides, Stage( stage ).HidesChrome );
    }

    private const string Idle = "idle";

    private const string Starting = "starting";

    private const string StartingEnded = "starting, recorder ended";

    private const string Running = "running";

    private const string FinishingStop = "finishing a stop";

    private const string FinishingRecover = "finishing a recovery";

    private const string FinishingAbandon = "finishing an abandon";

    private const string Started = "started";

    private const string EndedThis = "this recorder ended";

    private const string EndedOther = "another recorder ended";

    private const string FirstFrame = "first frame";

    private const string Stop = "stop";

    private const string Recover = "recover";

    private const string Abandon = "abandon";

    private const string AbandonEnded = "abandon ended";

    private const string Over = "over";

    private const long Since = 7;

    private static readonly OperationId This = new( 1 );

    private static readonly OperationId Other = new( 2 );

    private static RecordingStage Stage( string name ) => name switch
    {
        Idle => RecordingStage.Idle,
        Starting => new StartingRecording( This, false ),
        StartingEnded => new StartingRecording( This, true ),
        Running => new RunningRecording( This, Since ),
        FinishingStop => new FinishingRecording( RecordingFinish.Stop ),
        FinishingRecover => new FinishingRecording( RecordingFinish.Recover ),
        _ => new FinishingRecording( RecordingFinish.Abandon )
    };

    private static RecordingEvent Event( string name ) => name switch
    {
        Started => new RecordingEvent.Started( This ),
        EndedThis => new RecordingEvent.RecorderEnded( This ),
        EndedOther => new RecordingEvent.RecorderEnded( Other ),
        FirstFrame => new RecordingEvent.FirstFrame( Since ),
        Stop => RecordingEvent.Stop,
        Recover => RecordingEvent.Recover,
        Abandon => RecordingEvent.Abandon,
        AbandonEnded => RecordingEvent.AbandonEnded,
        _ => RecordingEvent.Over
    };
}
