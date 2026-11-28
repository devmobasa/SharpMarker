using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// Every phase of the capture barrier against every change: a phase moves only on the changes the table lists, and stays as it is on
/// every other one, since a late callback, feedback, cancellation, completion or tick can reach any phase.
/// </summary>
public sealed class CapturePhaseTests
{
    private const long Early = 10;

    private const long FeedbackDue = 100;

    private const long LaterFeedback = 200;

    private const long MonitorsDue = 600;

    private const long LaterMonitors = 700;

    private const long ConfirmationDue = 1500;

    private const long LaterConfirmation = 3000;

    private static readonly Action<CaptureBarrier> Start = _ => { };

    private static readonly Action<CaptureBarrier> NextStart = _ => { };

    private static readonly Action<CaptureBarrier> Begin = _ => { };

    private static readonly Action<CaptureBarrier> NextBegin = _ => { };

    private static readonly OperationId Owner = new( 1 );

    private static readonly OperationId Next = new( 2 );

    private static readonly OperationId Another = new( 9 );

    private static readonly Dictionary<string, CapturePhase> Phases = new( )
    {
        ["idle"] = CapturePhase.Idle.Now,
        ["hiding"] = new CapturePhase.Hiding( Owner, Start, ConfirmationDue, false ),
        ["hiding, canceled"] = new CapturePhase.Hiding( Owner, Start, ConfirmationDue, true ),
        ["confirming"] = new CapturePhase.Confirming( Owner, Start, ConfirmationDue, false, true, false, null ),
        ["confirming, framed"] = new CapturePhase.Confirming( Owner, Start, ConfirmationDue, false, true, true, FeedbackDue ),
        ["confirming, no feedback"] = new CapturePhase.Confirming( Owner, Start, ConfirmationDue, false, false, false, null ),
        ["confirming, canceled"] = new CapturePhase.Confirming( Owner, Start, ConfirmationDue, true, false, false, null ),
        ["awaiting monitors"] = new CapturePhase.AwaitingMonitors( Owner, CaptureBarrier.Presented, Begin, MonitorsDue ),
        ["acquiring"] = new CapturePhase.Acquiring( Owner ),
        ["unconfirmed"] = new CapturePhase.Unconfirmed( Owner ),
        ["restoring"] = new CapturePhase.Restoring( Owner )
    };

    private static readonly Dictionary<string, CaptureChange> Changes = new( )
    {
        ["begin"] = new( CaptureStep.Begin, Next, LaterConfirmation, Start: NextStart ),
        ["submitted"] = new( CaptureStep.Submitted, Owner, Feedback: true ),
        ["submitted without feedback"] = new( CaptureStep.Submitted, Owner ),
        ["frame callback"] = new( CaptureStep.FrameCallback, Owner, LaterFeedback ),
        ["another's frame callback"] = new( CaptureStep.FrameCallback, Another, LaterFeedback ),
        ["presented"] = new( CaptureStep.Feedback, Owner, Presented: true ),
        ["discarded"] = new( CaptureStep.Feedback, Owner ),
        ["another's feedback"] = new( CaptureStep.Feedback, Another, Presented: true ),
        ["tick"] = new( CaptureStep.Tick, Time: Early ),
        ["tick, feedback due"] = new( CaptureStep.Tick, Time: FeedbackDue ),
        ["tick, confirmation due"] = new( CaptureStep.Tick, Time: ConfirmationDue ),
        ["monitors awaited"] = new( CaptureStep.MonitorsAwaited, Time: LaterMonitors, Barrier: CaptureBarrier.Presented, Start: NextBegin ),
        ["monitors shown"] = new( CaptureStep.MonitorsShown ),
        ["monitors late"] = new( CaptureStep.MonitorsLate ),
        ["cancel"] = new( CaptureStep.Cancel, Owner ),
        ["another's cancel"] = new( CaptureStep.Cancel, Another ),
        ["complete"] = new( CaptureStep.Complete, Owner ),
        ["another's complete"] = new( CaptureStep.Complete, Another ),
        ["restore committed"] = new( CaptureStep.RestoreCommitted ),
        ["abandon"] = new( CaptureStep.Abandon )
    };

    /// <summary>Where each phase moves, and whom it tells; every change a phase does not list leaves it as it is and tells no one.</summary>
    private static readonly Dictionary<string, Dictionary<string, string>> Moves = new( )
    {
        ["idle"] = new( ) { ["begin"] = "hiding 2 by next start until 3000" },
        ["hiding"] = new( )
        {
            ["submitted"] = "confirming 1 by start until 1500, pending",
            ["submitted without feedback"] = "confirming 1 by start until 1500",
            ["tick, confirmation due"] = "unconfirmed 1; start Canceled",
            ["cancel"] = "hiding 1 by start until 1500, canceled",
            ["complete"] = "restoring 1",
            ["abandon"] = "idle; start Canceled"
        },
        ["hiding, canceled"] = new( )
        {
            ["submitted"] = "confirming 1 by start until 1500, canceled, pending",
            ["submitted without feedback"] = "confirming 1 by start until 1500, canceled",
            ["tick, confirmation due"] = "unconfirmed 1; start Canceled",
            ["cancel"] = "hiding 1 by start until 1500, canceled",
            ["complete"] = "restoring 1",
            ["abandon"] = "idle; start Canceled"
        },
        ["confirming"] = new( )
        {
            ["submitted"] = "confirming 1 by start until 1500, pending",
            ["submitted without feedback"] = "confirming 1 by start until 1500",
            ["frame callback"] = "confirming 1 by start until 200, pending, framed",
            ["presented"] = "acquiring 1; start Presented",
            ["discarded"] = "confirming 1 by start until 1500",
            ["tick, confirmation due"] = "unconfirmed 1; start Canceled",
            ["cancel"] = "confirming 1 by start until 1500, canceled, pending",
            ["complete"] = "restoring 1",
            ["abandon"] = "idle; start Canceled"
        },
        ["confirming, framed"] = new( )
        {
            ["submitted"] = "confirming 1 by start until 100, pending, framed",
            ["submitted without feedback"] = "confirming 1 by start until 100, framed",
            ["frame callback"] = "confirming 1 by start until 200, pending, framed",
            ["presented"] = "acquiring 1; start Presented",
            ["discarded"] = "acquiring 1; start FrameCallback",
            ["tick, feedback due"] = "acquiring 1; start FrameCallback",
            ["tick, confirmation due"] = "acquiring 1; start FrameCallback",
            ["cancel"] = "confirming 1 by start until 100, canceled, pending, framed",
            ["complete"] = "restoring 1",
            ["abandon"] = "idle; start Canceled"
        },
        ["confirming, no feedback"] = new( )
        {
            ["submitted"] = "confirming 1 by start until 1500, pending",
            ["submitted without feedback"] = "confirming 1 by start until 1500",
            ["frame callback"] = "acquiring 1; start FrameCallback",
            ["tick, confirmation due"] = "unconfirmed 1; start Canceled",
            ["cancel"] = "confirming 1 by start until 1500, canceled",
            ["complete"] = "restoring 1",
            ["abandon"] = "idle; start Canceled"
        },
        ["confirming, canceled"] = new( )
        {
            ["submitted"] = "confirming 1 by start until 1500, canceled, pending",
            ["submitted without feedback"] = "confirming 1 by start until 1500, canceled",
            ["frame callback"] = "acquiring 1; start Canceled",
            ["tick, confirmation due"] = "unconfirmed 1; start Canceled",
            ["cancel"] = "confirming 1 by start until 1500, canceled",
            ["complete"] = "restoring 1",
            ["abandon"] = "idle; start Canceled"
        },
        ["awaiting monitors"] = new( )
        {
            ["monitors shown"] = "acquiring 1; begin FrameCallback",
            ["monitors late"] = "unconfirmed 1; begin Canceled",
            ["cancel"] = "acquiring 1; begin Canceled",
            ["complete"] = "restoring 1",
            ["abandon"] = "idle; begin Canceled"
        },
        ["acquiring"] = new( )
        {
            ["monitors awaited"] = "awaiting monitors Presented by next begin until 700",
            ["complete"] = "restoring 1",
            ["abandon"] = "idle"
        },
        ["unconfirmed"] = new( ) { ["complete"] = "restoring 1", ["abandon"] = "idle" },
        ["restoring"] = new( ) { ["begin"] = "hiding 2 by next start until 3000", ["restore committed"] = "idle", ["abandon"] = "idle" }
    };

    public static IEnumerable<object[]> Pairs( ) =>
        from phase in Phases.Keys
        from change in Changes.Keys
        select new object[] { phase, change };

    [Theory]
    [MemberData( nameof( Pairs ) )]
    public void EveryChangeOfEveryPhaseLeadsWhereTheTableSays( string phase, string change )
    {
        var before = Phases[phase];
        var expected = Moves[phase].GetValueOrDefault( change, "stays" );

        Assert.Equal( expected, Describe( before, before.After( Changes[change] ) ) );
    }

    [Fact]
    public void TheTableNamesOnlyKnownPhasesAndChanges( )
    {
        Assert.Equal( Phases.Keys, Moves.Keys );
        Assert.All( Moves.Values.SelectMany( moves => moves.Keys ), change => Assert.Contains( change, Changes.Keys ) );
    }

    [Fact]
    public void EachPhaseSaysWhatItHoldsAndWhatItWaitsFor( )
    {
        Assert.Equal( ["hiding", "hiding, canceled", "confirming", "confirming, framed", "confirming, no feedback", "confirming, canceled",
            "awaiting monitors", "acquiring"], Named( phase => phase.Suppressed ) );

        Assert.Equal( ["confirming", "confirming, framed", "confirming, no feedback", "confirming, canceled", "awaiting monitors", "acquiring"],
            Named( phase => phase.HoldsFrames ) );

        Assert.Equal( ["hiding", "hiding, canceled", "confirming", "confirming, framed", "confirming, no feedback", "confirming, canceled"],
            Named( phase => phase.WaitingStart == Start ) );

        Assert.Equal( ["idle", "restoring"], Named( phase => phase.Owner is null ) );
        Assert.Equal( [ConfirmationDue, ConfirmationDue, ConfirmationDue, FeedbackDue, ConfirmationDue, ConfirmationDue, MonitorsDue],
            Phases.Values.Select( phase => phase.NextDeadline ).OfType<long>( ) );
    }

    /// <summary>The barrier takes its phase before it tells anyone, so a start that waits for the other monitors moves on from there.</summary>
    [Fact]
    public void AStartThatWaitsForTheOtherMonitorsFindsItsPhaseAlreadyTaken( )
    {
        var begins = new List<CaptureBarrier>( );
        var barrier = new CaptureSuppression( TimeProvider.System );
        Assert.True( barrier.Begin( Owner, started => barrier.AwaitMonitors( started, begins.Add ) ) );

        barrier.Submitted( Owner, false );
        barrier.FrameCallback( Owner );
        Assert.NotNull( barrier.MonitorsDeadline );
        Assert.Empty( begins );
        barrier.MonitorsShown( );

        Assert.Equal( [CaptureBarrier.FrameCallback], begins );
        Assert.Null( barrier.MonitorsDeadline );
        Assert.True( barrier.HoldsFrames );
    }

    private static string[] Named( Func<CapturePhase, bool> test ) => [.. Phases.Where( phase => test( phase.Value ) ).Select( phase => phase.Key )];

    private static string Describe( CapturePhase before, CaptureMove move )
    {
        if ( ReferenceEquals( move.Next, before ) && move.Notify is null )
        {
            return "stays";
        }

        var told = move.Notify is null ? "" : $"; {Name( move.Notify )} {move.Barrier}";

        return Describe( move.Next ) + told;
    }

    private static string Describe( CapturePhase phase ) => phase switch
    {
        CapturePhase.Idle => "idle",
        CapturePhase.Hiding hiding => Describe( hiding ),
        CapturePhase.Confirming confirming => Describe( confirming ),
        CapturePhase.AwaitingMonitors awaiting => $"awaiting monitors {awaiting.Barrier} by {Name( awaiting.Begin )} until {awaiting.Deadline}",
        CapturePhase.Acquiring acquiring => $"acquiring {acquiring.Operation.Value}",
        CapturePhase.Unconfirmed unconfirmed => $"unconfirmed {unconfirmed.Operation.Value}",
        CapturePhase.Restoring restoring => $"restoring {restoring.Operation.Value}",
        _ => throw new InvalidOperationException( phase.GetType( ).Name )
    };

    private static string Describe( CapturePhase.Hiding hiding )
    {
        var canceled = hiding.Canceled ? ", canceled" : "";

        return $"hiding {hiding.Operation.Value} by {Name( hiding.Start )} until {hiding.Deadline}{canceled}";
    }

    private static string Describe( CapturePhase.Confirming confirming )
    {
        var canceled = confirming.Canceled ? ", canceled" : "";
        var pending = confirming.FeedbackPending ? ", pending" : "";
        var framed = confirming.Framed ? ", framed" : "";

        return $"confirming {confirming.Operation.Value} by {Name( confirming.Start )} until {confirming.NextDeadline}{canceled}{pending}{framed}";
    }

    private static string Name( Action<CaptureBarrier> callback )
    {
        if ( callback == Start )
        {
            return "start";
        }

        if ( callback == NextStart )
        {
            return "next start";
        }

        if ( callback == Begin )
        {
            return "begin";
        }

        if ( callback == NextBegin )
        {
            return "next begin";
        }

        throw new InvalidOperationException( "The move told a callback the table does not know." );
    }
}
