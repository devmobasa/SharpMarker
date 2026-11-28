using System.Text.Json.Nodes;

namespace SharpMarker.Tooling;

public static class CadenceAttribution
{
    public static JsonObject Analyze( string server, string client, string owner, int surface, double start, double end, double period = 1000d / 60 )
    {
        if ( !double.IsFinite( start ) || !double.IsFinite( end ) || end <= start || !double.IsFinite( period ) || period <= 0 )
        {
            throw new ArgumentException( "Attribution requires a finite positive measurement window and refresh period." );
        }

        var phases = OwnerPhase.Parse( owner );
        var wire = new CadenceWire( server, client, surface, start, end );
        var inputs = MatchDispatch( wire, phases, start, end, period / 1000 );
        var waits = WaitIntervals( phases );
        var raw = new List<double>( );
        var attributable = new List<double>( );
        var idle = 0;
        var prior = start;
        var pending = false;
        foreach ( var boundary in TraceStatistics.Slots( wire
                     .Callbacks.Order( )
                     .ToArray( ), end, period / 1000 ) )
        {
            if ( boundary < start )
            {
                continue;
            }

            var (eligible, landed, remainder) = TraceStatistics.Submission( inputs.Changed, wire.Commits, prior, boundary, pending );
            pending = remainder;
            var waiting = waits.Any( wait => wait.Start <= boundary && boundary <= wait.End && wait.Waiting );
            var delayed = inputs.Late.Any( range => range.Start <= boundary && boundary <= range.End );
            if ( eligible && !landed )
            {
                raw.Add( boundary );
            }
            else if ( !eligible )
            {
                idle++;
            }

            if ( (eligible && !landed && !waiting) || delayed )
            {
                attributable.Add( boundary );
            }

            prior = boundary;
        }

        var steady = phases
            .Where( phase => start <= phase.Time && phase.Time <= end )
            .ToArray( );

        var receipt = OwnerMetrics( steady, period );
        receipt[PropertyNames.Complete] = wire.Callbacks.Count > 0 &&
                                          waits.Count > 0 &&
                                          inputs.Changed.Count > 0 &&
                                          inputs.Matched == inputs.Changed.Count &&
                                          inputs.Unmatched + wire.Unmatched == 0;

        receipt[ProtocolNames.AppAttributableMisses] = attributable.Count;
        receipt[ProtocolNames.RawMissedVblanks] = raw.Count;
        receipt[ProtocolNames.IdleVblanks] = idle;
        receipt[LocalNames.MissedBoundariesS] = Values( raw );
        receipt[LocalNames.AppAttributableBoundariesS] = Values( attributable );
        receipt[LocalNames.ChangedInputs] = inputs.Changed.Count;
        receipt[LocalNames.MatchedDispatches] = inputs.Matched;
        receipt[LocalNames.UnmatchedEvents] = inputs.Unmatched + wire.Unmatched;
        receipt[LocalNames.DispatchP95Ms] = TraceStatistics
            .Timing( inputs.Delays )[ProtocolNames.P95Ms]
            ?.DeepClone( );

        receipt[LocalNames.LateDispatchEvents] = inputs.Late.Count;
        receipt[LocalNames.DispatchDelays] = TraceStatistics.Timing( inputs.Delays );
        receipt[LocalNames.ServerCallbackIntervals] = TraceStatistics.Timing( TraceStatistics.Intervals( wire.Callbacks ) );
        receipt[LocalNames.ClientCallbackIntervals] = TraceStatistics.Timing( TraceStatistics.Intervals( wire.ClientCallbacks ) );

        return receipt;
    }

    private sealed class DispatchEvidence
    {
        internal List<double> Changed { get; } = [];

        internal List<double> Delays { get; } = [];

        internal List<(double Start, double End)> Late { get; } = [];

        internal int Matched { get; set; }

        internal int Unmatched { get; set; }
    }

    private static DispatchEvidence MatchDispatch( CadenceWire wire, IReadOnlyList<OwnerPhase> phases, double start, double end, double period )
    {
        var evidence = new DispatchEvidence( );
        var dispatches = phases
            .Where( phase => phase.Phase == ProtocolNames.InputStart && double.IsFinite( phase.X ) )
            .ToArray( );

        var dispatchIndex = 0;
        PointerMotion? previous = null;
        foreach ( var motion in wire.Motions )
        {
            if ( previous is not null && motion.X == previous.X && motion.Y == previous.Y )
            {
                continue;
            }

            previous = motion;
            if ( motion.Time < start || motion.Time > end )
            {
                continue;
            }

            evidence.Changed.Add( motion.Time );
            var found = Array.FindIndex( dispatches, dispatchIndex, phase => phase.Time >= motion.Time - .001 && phase.X == motion.X && phase.Y == motion.Y );
            if ( found < 0 )
            {
                evidence.Unmatched++;

                continue;
            }

            var item = dispatches[found];
            dispatchIndex = found + 1;
            var delay = Math.Max( 0, item.Time - motion.Time );
            evidence.Delays.Add( delay * 1000 );
            evidence.Matched++;
            if ( delay > period )
            {
                evidence.Late.Add( (motion.Time, item.Time) );
            }
        }

        return evidence;
    }

    private static List<(double Start, double End, bool Waiting)> WaitIntervals( IReadOnlyList<OwnerPhase> phases )
    {
        var waits = new List<(double, double, bool)>( );
        OwnerPhase? begin = null;
        foreach ( var item in phases )
        {
            if ( item.Phase == LocalNames.PollBegin )
            {
                begin = item;
            }
            else if ( item.Phase == ProtocolNames.PollReturn && begin is not null )
            {
                waits.Add( (begin.Time, item.Time, begin.Waiting) );
                begin = null;
            }
        }

        return waits;
    }

    private static JsonArray Values( IEnumerable<double> values ) => new( values
        .Select( value => ( JsonNode? ) JsonValue.Create( value ) )
        .ToArray( ) );

    private static JsonObject OwnerMetrics( OwnerPhase[] steady, double period )
    {
        var switches = new JsonObject( );
        var blocked = new JsonArray( );
        for ( var index = 1; index < steady.Length; index++ )
        {
            var before = steady[index - 1];
            var after = steady[index];
            var count = Math.Max( 0, after.Voluntary - before.Voluntary );
            switches[before.Phase] = ReceiptValues.Number( switches[before.Phase] ) + count;
            var elapsed = (after.Time - before.Time) * 1000;
            if ( count > 0 && elapsed > period )
            {
                blocked.Add( new JsonObject
                {
                    [LocalNames.From] = before.Phase,
                    [LocalNames.To] = after.Phase,
                    [LocalNames.ElapsedMs] = elapsed,
                    [ProtocolNames.ThreadCpuMs] = (after.Cpu - before.Cpu) / 1e6,
                    [LocalNames.VoluntarySwitches] = count
                } );
            }
        }

        var counts = new JsonObject( );
        foreach ( var group in steady
                     .GroupBy( phase => phase.Phase )
                     .OrderBy( group => group.Key, StringComparer.Ordinal ) )
        {
            counts[group.Key] = group.Count( );
        }

        return new( )
        {
            [ProtocolNames.ThreadCpuMs] = Delta( item => item.Cpu ) / 1e6,
            [ProtocolNames.InvoluntaryContextSwitches] = Delta( item => item.Involuntary ),
            [ProtocolNames.VoluntaryContextSwitches] = Delta( item => item.Voluntary ),
            [ProtocolNames.GcPauseMs] = Delta( item => item.Gc ) / 10000d,
            [ProtocolNames.RenderTimes] = TraceStatistics.Timing( OwnerPhase.Durations( steady, ProtocolNames.RenderStart, ProtocolNames.RenderEnd ) ),
            [LocalNames.InputTimes] = TraceStatistics.Timing( OwnerPhase.Durations( steady, ProtocolNames.InputStart, ProtocolNames.InputEnd ) ),
            [LocalNames.PhaseVoluntaryContextSwitches] = switches,
            [LocalNames.BlockedIntervals] = blocked,
            [ProtocolNames.PhaseCounts] = counts
        };

        long Delta( Func<OwnerPhase, long> field ) => steady.Length == 0 ? 0 : Math.Max( 0, field( steady[^1] ) - field( steady[0] ) );
    }
}

file static class LocalNames
{
    internal const string AppAttributableBoundariesS = "app_attributable_boundaries_s";

    internal const string BlockedIntervals = "blocked_intervals";

    internal const string ChangedInputs = "changed_inputs";

    internal const string ClientCallbackIntervals = "client_callback_intervals";

    internal const string DispatchDelays = "dispatch_delays";

    internal const string DispatchP95Ms = "dispatch_p95_ms";

    internal const string ElapsedMs = "elapsed_ms";

    internal const string From = "from";

    internal const string InputTimes = "input_times";

    internal const string LateDispatchEvents = "late_dispatch_events";

    internal const string MatchedDispatches = "matched_dispatches";

    internal const string MissedBoundariesS = "missed_boundaries_s";

    internal const string PhaseVoluntaryContextSwitches = "phase_voluntary_context_switches";

    internal const string PollBegin = "poll_begin";

    internal const string ServerCallbackIntervals = "server_callback_intervals";

    internal const string To = "to";

    internal const string UnmatchedEvents = "unmatched_events";

    internal const string VoluntarySwitches = "voluntary_switches";
}
