using System.Text.Json.Nodes;
using static SharpMarker.Tooling.ReceiptValues;

namespace SharpMarker.Tooling;

public static class CampaignReceipts
{
    public const int MinimumEligibleRuns = 5;

    public static IReadOnlyList<string> Modes( int count )
    {
        if ( count < MinimumEligibleRuns * 2 || count % 2 != 0 )
        {
            throw new ArgumentException( "Use at least ten alternating runs and an even run count." );
        }

        return Enumerable
            .Range( 0, count )
            .Select( index => index % 2 == 0 ? "integer" : "fractional" )
            .ToArray( );
    }

    /// <summary>Python's run.get('cadence_eligible', True): only an absent field is eligible by default; JSON null is not.</summary>
    private static bool Eligible( JsonNode? run )
    {
        if ( run is not JsonObject fields || !fields.TryGetPropertyValue( LocalNames.CadenceEligible, out var value ) )
        {
            return true;
        }

        return value is not null && Flag( value );
    }

    public static JsonObject Scaling( JsonArray runs )
    {
        var eligible = runs
            .Where( Eligible )
            .OfType<JsonObject>( )
            .ToArray( );

        var excluded = runs.Count - eligible.Length;
        var groups = new[] { "integer", "fractional" }.ToDictionary( mode => mode, mode => eligible
            .Where( run => Text( run[PropertyNames.Mode] ) == mode )
            .ToArray( ), StringComparer.Ordinal );

        if ( groups.Values.Any( group => group.Length < MinimumEligibleRuns ) )
        {
            if ( excluded == 0 )
            {
                throw new ArgumentException( "At least five runs per scaling mode are required." );
            }

            return new( )
            {
                [LocalNames.OwnerConfirmationRequired] = true,
                [LocalNames.SuggestedMode] = null,
                [LocalNames.ExcludedRuns] = excluded,
                [PropertyNames.Reason] = "At least five injection-eligible runs per mode are required; rerun on a quiet machine"
            };
        }

        var medians = new JsonObject( );
        foreach ( var (mode, group) in groups )
        {
            var summary = new JsonObject( );
            foreach ( var metric in new[] { ProtocolNames.CallbackIntervals, ProtocolNames.RenderTimes } )
            {
                summary[metric] = TraceStatistics.Median( group.Select( run => run[PropertyNames.Gestures]!
                    .AsObject( )
                    .Select( gesture => RequiredP95( gesture.Value, metric ) )
                    .Max( ) ) );
            }

            medians[mode] = summary;
        }

        var adopt =
            Number( medians[PropertyNames.Fractional]![ProtocolNames.CallbackIntervals] ) <=
            1.1 * Number( medians[LocalNames.Integer]![ProtocolNames.CallbackIntervals] ) &&
            Number( medians[PropertyNames.Fractional]![ProtocolNames.RenderTimes] ) <= Number( medians[LocalNames.Integer]![ProtocolNames.RenderTimes] );

        return new( )
        {
            [LocalNames.MediansOfRunP95Ms] = medians,
            [LocalNames.SuggestedMode] = adopt ? "fractional" : "integer",
            [LocalNames.OwnerConfirmationRequired] = true,
            [LocalNames.ExcludedRuns] = excluded
        };
    }

    private static double RequiredP95( JsonNode? gesture, string metric )
    {
        var value = gesture?[metric]?[ProtocolNames.P95Ms] ?? throw new InvalidDataException( "Missing measured p95: " + metric );
        var number = Number( value );
        if ( !double.IsFinite( number ) || number < 0 )
        {
            throw new InvalidDataException( "Invalid measured p95: " + metric );
        }

        return number;
    }
}

file static class LocalNames
{
    internal const string CadenceEligible = "cadence_eligible";

    internal const string ExcludedRuns = "excluded_runs";

    internal const string Integer = "integer";

    internal const string MediansOfRunP95Ms = "medians_of_run_p95_ms";

    internal const string OwnerConfirmationRequired = "owner_confirmation_required";

    internal const string SuggestedMode = "suggested_mode";
}
