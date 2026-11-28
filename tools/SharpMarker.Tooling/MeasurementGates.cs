using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static SharpMarker.Tooling.ReceiptValues;

namespace SharpMarker.Tooling;

public static class MeasurementGates
{
    // An ordinary gesture's median render p95 limit, larger for buffers at least LargeBufferWidth pixels wide.
    private const double RenderLimitMs = 2;

    private const double LargeBufferRenderLimitMs = 4;

    private const int LargeBufferWidth = 4608;

    private static bool ValidNumber( JsonNode? node ) => node is not null &&
                                                         node.GetValueKind( ) == System.Text.Json.JsonValueKind.Number &&
                                                         double.IsFinite( Number( node ) ) &&
                                                         Number( node ) >= 0;

    /// <summary>Python's truthiness: a missing, null or empty input_cadence object is not a measured window.</summary>
    private static bool HasCadence( JsonNode window ) => window[ProtocolNames.InputCadence] is JsonObject { Count: > 0 };

    private static bool ValidQuantile( JsonNode? window, string field ) =>
        Number( window?[field]?[PropertyNames.Samples] ) > 0 && ValidNumber( window?[field]?[ProtocolNames.P95Ms] );

    public static JsonObject Phase5( JsonArray runs, IReadOnlyList<string>? required = null, IReadOnlyList<int>? counts = null )
    {
        required ??= ["toolbar", "width", "stroke", "spotlight", "zoom", "pan"];
        counts ??= [200, 10000];
        var failures = new List<string>( );
        var summaries = new JsonObject( );
        foreach ( var count in counts )
        {
            var candidates = runs
                .Where( run => Number( run?[PropertyNames.Shapes] ) == count )
                .ToArray( );

            if ( candidates.Length < 5 )
            {
                failures.Add( $"{count} shapes: fewer than five runs" );

                continue;
            }

            foreach ( var gesture in required )
            {
                var windows = candidates
                    .Select( run => run?[PropertyNames.Gestures]?[gesture] )
                    .ToArray( );

                if ( windows.Any( window =>
                        window is null ||
                        !ValidQuantile( window, PropertyNames.RenderTimes ) ||
                        !ValidQuantile( window, PropertyNames.CallbackIntervals ) ||
                        !HasCadence( window ) ) )
                {
                    failures.Add( $"{gesture}: missing measured windows" );

                    continue;
                }

                var summary = Summarize( windows );
                summaries[$"{count}-{gesture}"] = summary;
                EvaluateWindow( gesture, windows, summary, failures );
            }
        }

        var receipt = GateReceipt( ProtocolNames.G1, failures, summaries );
        receipt[ProtocolNames.LargeBufferAndMemoryGates] = "evaluated separately; this verdict covers nested cadence windows only";

        return receipt;
    }

    private static void EvaluateWindow( string gesture, JsonNode?[] windows, JsonObject summary, List<string> failures )
    {
        if ( gesture is TokenNames.Zoom or TokenNames.Pan )
        {
            summary[ProtocolNames.CachedDocumentRepaints] = windows.Sum( window => Number( window![ProtocolNames.TransientDocumentRepaints] ) );
            summary[ProtocolNames.AdaptiveSharpFrames] = windows.Sum( window => Number( window![ProtocolNames.AdaptiveSharpFrames] ) );
            Require( Number( summary[ProtocolNames.CachedDocumentRepaints] ) == 0, "cached path repainted the document during motion" );
            Require( windows.All( window => window![ProtocolNames.SettleWindow] is not null ), "missing sharp settle window" );
            Require(
                windows.All( window => Number( window![ProtocolNames.SettleWindow]?[ProtocolNames.DocumentRepaints], -1 ) == 1 ||
                                       (Number( window[ProtocolNames.AdaptiveSharpFrames] ) > 0 &&
                                        Number( window[ProtocolNames.SettleWindow]?[ProtocolNames.DocumentRepaints], -1 ) == 0) ),
                "expected one sharp settle repaint, or an already-sharp adaptive frame" );

            summary[ProtocolNames.SettleDocumentRepaints] = new JsonArray( windows
                .Select( window => window![ProtocolNames.SettleWindow]?[ProtocolNames.DocumentRepaints]
                    ?.DeepClone( ) )
                .ToArray( ) );
        }
        else
        {
            var limit = Number( windows[0]![ProtocolNames.BufferWidth] ) >= LargeBufferWidth ? LargeBufferRenderLimitMs : RenderLimitMs;
            Require( Number( summary[ProtocolNames.CallbackP95MedianMs] ) <= 18.4, "callback median p95 exceeds 18.4 ms" );
            Require( Number( summary[ProtocolNames.RenderP95MedianMs] ) <= limit, "render median p95 exceeds gate" );
            Require( Number( summary[ProtocolNames.FullWireFrames] ) == 0, "full wire frame during ordinary gesture" );
        }

        void Require( bool condition, string message )
        {
            if ( !condition )
            {
                failures.Add( $"{gesture}: {message}" );
            }
        }
    }

    private static JsonObject Summarize( JsonNode?[] windows ) => new( )
    {
        [ProtocolNames.CallbackP95MedianMs] =
            TraceStatistics.Median( windows.Select( window => Number( window![ProtocolNames.CallbackIntervals]![ProtocolNames.P95Ms] ) ) ),
        [ProtocolNames.RenderP95MedianMs] =
            TraceStatistics.Median( windows.Select( window => Number( window![ProtocolNames.RenderTimes]![ProtocolNames.P95Ms] ) ) ),
        [PropertyNames.Misses] = windows.Sum( window => Number( window![ProtocolNames.InputCadence]![ProtocolNames.MissedVblanks] ) ),
        [ProtocolNames.FullWireFrames] = windows.Sum( window => Number( window![ProtocolNames.FullDamageCommits] ) ),
        [PropertyNames.Runs] = windows.Length
    };

    private static JsonObject GateReceipt( string name, IReadOnlyList<string> failures, JsonObject summaries ) => new( )
    {
        [PropertyNames.Gate] = name,
        [PropertyNames.Passed] = failures.Count == 0,
        [PropertyNames.Failures] = Strings( failures ),
        [PropertyNames.Summaries] = summaries,
        [ProtocolNames.PhysicalDisplay] = false
    };

    public static JsonObject Memory( JsonArray samples )
    {
        var failures = new List<string>( );
        var metrics = new JsonObject( );
        if ( samples.Count < 100 || samples.Any( sample => !Flag( sample?[PropertyNames.SharpBarrier] ) ) )
        {
            failures.Add( "Require 100 post-sharp samples" );
        }
        else
        {
            foreach ( var name in new[] { ProtocolNames.AnonymousRssKib, ProtocolNames.ManagedHeapKib } )
            {
                var values = samples
                    .Select( sample => MemoryValue( sample!, name ) )
                    .ToArray( );

                var tail = values
                    .TakeLast( 80 )
                    .ToArray( );

                var center = (tail.Length - 1) / 2.0;
                var mean = tail.Average( );
                var slope = tail
                                .Select( ( value, index ) => (index - center) * (value - mean) )
                                .Sum( ) /
                            tail
                                .Select( ( _, index ) => Math.Pow( index - center, 2 ) )
                                .Sum( );

                var firstMean = values
                    .Take( 20 )
                    .Average( );

                var lastMean = values
                    .TakeLast( 20 )
                    .Average( );

                var increase = lastMean - firstMean;
                metrics[name] = new JsonObject
                {
                    [ProtocolNames.SlopeKibPerCycle] = slope,
                    [ProtocolNames.Last20MinusFirst20Kib] = increase,
                    [ProtocolNames.First20MeanKib] = firstMean,
                    [ProtocolNames.Last20MeanKib] = lastMean
                };

                if ( slope >= 16 || increase > 1024 )
                {
                    failures.Add( name + ": retention exceeds gate" );
                }
            }
        }

        return new JsonObject
        {
            [PropertyNames.Passed] = failures.Count == 0,
            [PropertyNames.Failures] = Strings( failures ),
            [PropertyNames.Metrics] = metrics
        };
    }

    private static double MemoryValue( JsonNode sample, string name )
    {
        if ( name == ProtocolNames.ManagedHeapKib )
        {
            return Number( sample[PropertyNames.ManagedHeapBytes] ) / 1024;
        }

        var match = Regex.Match( Text( sample[PropertyNames.SmapsAfter] ), RegexPatterns.AnonymousSDKB, RegexOptions.Multiline );
        if ( !match.Success )
        {
            throw new InvalidDataException( "Missing anonymous memory from smaps_rollup" );
        }

        return double.Parse( match.Groups[1].Value, CultureInfo.InvariantCulture );
    }
}
