using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

/// <summary>
/// Every stage of the session panel's file operation against every event: a request waits for the save in flight and then starts or is
/// given up, or is cancelled while it waits; a worker runs until it reports; a delivery is handed over while nothing runs. Every other pair,
/// as a report or a cancel of another operation, leaves the stage as it was; none throws.
/// </summary>
public sealed class SessionFileStageTests
{
    public static TheoryData<string, string, string> Transitions
    {
        get
        {
            var rows = new TheoryData<string, string, string>( );
            foreach ( var (state, results) in Expected )
            {
                for ( var index = 0; index < Events.Length; index++ )
                {
                    rows.Add( state, Events[index], results[index] );
                }
            }

            return rows;
        }
    }

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachEventLeadsFromEachStateWhereTheTableSays( string state, string change, string expected )
    {
        var step = State( state )
            .After( Event( change ) );

        Assert.Equal( expected, Describe( step ) );
    }

    [Fact]
    public void TheTableListsEveryStateAgainstEveryEvent( )
    {
        Assert.Equal( [Idle, Waiting, Running, Delivering], Expected.Keys );
        Assert.All( Expected.Values, results => Assert.Equal( Events.Length, results.Length ) );
    }

    private static readonly SessionFileRequest First = Request( 1 );

    private static readonly SessionFileDelivery Delivery = new( new SessionOperationResult( null ), [], SessionFileAction.Info );

    private static readonly string[] Events =
    [
        WaitedForASave, WorkerStarted, WorkerEnded, OtherWorkerEnded, Cancelled, OtherCancelled, SaveEndedWhileAnotherRuns, Saved, SaveFailed,
        Delivered, DeliveryEnded
    ];

    private static readonly Dictionary<string, string[]> Expected = new( )
    {
        [Idle] = [Waiting2, Running2, Idle, Idle, Idle, Idle, Idle, Idle, Idle, Delivering1, Idle],
        [Waiting] = [Waiting2, Running2, Waiting1, Waiting1, "idle; cancels 1", Waiting1, Waiting1, "idle; starts 1", "idle; gives up 1", Waiting1, Waiting1],
        [Running] = [Waiting2, Running2, Idle, Running1, Running1, Running1, Running1, Running1, Running1, Running1, Running1],
        [Delivering] = [Waiting2, Running2, Delivering1, Delivering1, Delivering1, Delivering1, Delivering1, Delivering1, Delivering1, Delivering1, Idle]
    };

    private static SessionFileRequest Request( ulong operation ) => new( new( operation ), SessionFileAction.Clear, null, Session.Create( "Session" ) );

    private static SessionFileStage State( string state ) => state switch
    {
        Waiting => new SessionFileStage.Waiting( First ),
        Running => new SessionFileStage.Running( new( 1 ) ),
        Delivering => new SessionFileStage.Delivering( new( 1 ), Delivery ),
        _ => SessionFileStage.Idle
    };

    private static SessionFileEvent Event( string change ) => change switch
    {
        WaitedForASave => new SessionFileEvent.Waited( Request( 2 ) ),
        WorkerStarted => new SessionFileEvent.WorkerStarted( new( 2 ) ),
        WorkerEnded => new SessionFileEvent.WorkerEnded( new( 1 ) ),
        OtherWorkerEnded => new SessionFileEvent.WorkerEnded( new( 3 ) ),
        Cancelled => new SessionFileEvent.Cancelled( new( 1 ) ),
        OtherCancelled => new SessionFileEvent.Cancelled( new( 3 ) ),
        SaveEndedWhileAnotherRuns => new SessionFileEvent.SaveEnded( true, true ),
        Saved => new SessionFileEvent.SaveEnded( false, true ),
        SaveFailed => new SessionFileEvent.SaveEnded( false, false ),
        Delivered => new SessionFileEvent.Delivered( new( 1 ), Delivery ),
        _ => SessionFileEvent.HandedOver
    };

    private static string Describe( SessionFileStep step )
    {
        var stage = step.Next switch
        {
            SessionFileStage.Waiting waiting => "waiting " + waiting.Request.Operation.Value,
            SessionFileStage.Running running => "running " + running.Operation.Value,
            SessionFileStage.Delivering delivering => "delivering " + delivering.Operation.Value,
            _ => Idle
        };

        var work = step.Work switch
        {
            SessionFileStageWork.Start => "; starts ",
            SessionFileStageWork.Cancel => "; cancels ",
            SessionFileStageWork.GiveUp => "; gives up ",
            _ => ""
        };

        return step.Request is { } request ? stage + work + request.Operation.Value : stage + work;
    }

    private const string Idle = "idle";

    private const string Waiting = "waiting";

    private const string Running = "running";

    private const string Delivering = "delivering";

    private const string Waiting1 = "waiting 1";

    private const string Waiting2 = "waiting 2";

    private const string Running1 = "running 1";

    private const string Running2 = "running 2";

    private const string Delivering1 = "delivering 1";

    private const string WaitedForASave = "a request waits for the save in flight";

    private const string WorkerStarted = "a worker started";

    private const string WorkerEnded = "its worker reported";

    private const string OtherWorkerEnded = "another worker reported";

    private const string Cancelled = "it was cancelled";

    private const string OtherCancelled = "another operation was cancelled";

    private const string SaveEndedWhileAnotherRuns = "a save ended while another is in flight";

    private const string Saved = "the save ended, saved";

    private const string SaveFailed = "the save ended, failed or stopping";

    private const string Delivered = "a delivery is handed over";

    private const string DeliveryEnded = "the delivery was taken";
}
