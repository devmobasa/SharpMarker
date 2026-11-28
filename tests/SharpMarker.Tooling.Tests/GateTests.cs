using System.Text.Json.Nodes;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class GateTests
{
    [Fact]
    public void Phase5UsesMedianRunP95AndSummedMissesWithSeparateSharpSettle( )
    {
        var runs = new JsonArray( );
        for ( var index = 0; index < 5; index++ )
        {
            var window = JsonNode.Parse( """
                                         {"callback_intervals":{"samples":100,"p95_ms":16.7},"render_times":{"samples":100,"p95_ms":1},
                                          "full_damage_commits":0,"input_cadence":{"missed_vblanks":0},"buffer_width":1920,
                                          "transient_document_repaints":0,"adaptive_sharp_frames":0,"settle_window":{"document_repaints":1}}
                                         """ )!;

            if ( index == 4 )
            {
                window["callback_intervals"]!["p95_ms"] = 40;
            }

            runs.Add( new JsonObject { ["shapes"] = 200, ["gestures"] = new JsonObject { ["toolbar"] = window, ["zoom"] = window.DeepClone( ) } } );
        }

        Assert.True( MeasurementGates
            .Phase5( runs, ["toolbar", "zoom"], [200] )["passed"]!.GetValue<bool>( ) );

        runs[^1]!["gestures"]!["toolbar"]!["input_cadence"]!["missed_vblanks"] = 1;
        var missed = MeasurementGates.Phase5( runs, ["toolbar", "zoom"], [200] );
        Assert.True( missed["passed"]!.GetValue<bool>( ) );
        Assert.Equal( 1, missed["summaries"]!["200-toolbar"]!["misses"]!.GetValue<double>( ) );

        runs[^1]!["gestures"]!["zoom"]!["settle_window"]!["document_repaints"] = 0;
        Assert.False( MeasurementGates
            .Phase5( runs, ["toolbar", "zoom"], [200] )["passed"]!.GetValue<bool>( ) );

        runs[^1]!["gestures"]!["zoom"]!["adaptive_sharp_frames"] = 100;
        Assert.True( MeasurementGates
            .Phase5( runs, ["toolbar", "zoom"], [200] )["passed"]!.GetValue<bool>( ) );

        Assert.False( MeasurementGates
            .Phase5( new JsonArray( ) )["passed"]!.GetValue<bool>( ) );
    }

    [Fact]
    public void Phase5HoldsOrdinaryRenderToTwoMillisecondsOrFourOnBuffersAtLeast4608Wide( )
    {
        var runs = ToolbarRuns( """
                                {"callback_intervals":{"samples":100,"p95_ms":16.7},"render_times":{"samples":100,"p95_ms":3},
                                 "full_damage_commits":0,"input_cadence":{"missed_vblanks":0},"buffer_width":4608}
                                """ );

        var large = MeasurementGates.Phase5( runs, ["toolbar"], [200] );

        foreach ( var run in runs )
        {
            run!["gestures"]!["toolbar"]!["buffer_width"] = 4607;
        }

        var ordinary = MeasurementGates.Phase5( runs, ["toolbar"], [200] );

        Assert.True( large["passed"]!.GetValue<bool>( ) );
        Assert.Equal( new[] { "toolbar: render median p95 exceeds gate" }, ordinary["failures"]!
            .AsArray( )
            .Select( failure => failure!.GetValue<string>( ) ) );
    }

    [Fact]
    public void AnEmptyInputCadenceObjectIsAMissingMeasuredWindowLikePython( )
    {
        var runs = ToolbarRuns( """
                                {"callback_intervals":{"samples":100,"p95_ms":16.7},"render_times":{"samples":100,"p95_ms":1},
                                 "full_damage_commits":0,"input_cadence":{"missed_vblanks":0},"buffer_width":1920}
                                """ );

        Assert.True( MeasurementGates
            .Phase5( runs, ["toolbar"], [200] )["passed"]!.GetValue<bool>( ) );

        runs[0]!["gestures"]!["toolbar"]!["input_cadence"] = new JsonObject( );

        var receipt = MeasurementGates.Phase5( runs, ["toolbar"], [200] );

        Assert.False( receipt["passed"]!.GetValue<bool>( ) );
        Assert.Equal( new[] { "toolbar: missing measured windows" }, receipt["failures"]!
            .AsArray( )
            .Select( failure => failure!.GetValue<string>( ) ) );
    }

    /// <summary>Five runs of 200 shapes whose toolbar gesture measured the given window.</summary>
    private static JsonArray ToolbarRuns( string window )
    {
        var runs = new JsonArray( );
        for ( var index = 0; index < 5; index++ )
        {
            runs.Add( new JsonObject { ["shapes"] = 200, ["gestures"] = new JsonObject { ["toolbar"] = JsonNode.Parse( window ) } } );
        }

        return runs;
    }

    [Fact]
    public void MemoryRequiresOneHundredSharpBarriersAndRejectsManagedOrAnonymousGrowth( )
    {
        var samples = new JsonArray( Enumerable
            .Range( 0, 100 )
            .Select( _ => ( JsonNode ) new JsonObject
            {
                ["SharpBarrier"] = true,
                ["ManagedHeapBytes"] = 1024 * 1024,
                ["SmapsAfter"] = "Anonymous: 10000 kB\n"
            } )
            .ToArray( ) );

        Assert.True( MeasurementGates
            .Memory( samples )["passed"]!.GetValue<bool>( ) );

        for ( var index = 0; index < samples.Count; index++ )
        {
            samples[index]!["ManagedHeapBytes"] = 1024 * 1024 + index * 20 * 1024;
        }

        Assert.False( MeasurementGates
            .Memory( samples )["passed"]!.GetValue<bool>( ) );

        for ( var index = 0; index < samples.Count; index++ )
        {
            samples[index]!["ManagedHeapBytes"] = 1024 * 1024;
            samples[index]!["SmapsAfter"] = $"Anonymous: {10000 + index * 20} kB\n";
        }

        Assert.False( MeasurementGates
            .Memory( samples )["passed"]!.GetValue<bool>( ) );

        samples[0]!["SharpBarrier"] = false;
        Assert.False( MeasurementGates
            .Memory( samples )["passed"]!.GetValue<bool>( ) );

        samples[0]!["SharpBarrier"] = true;
        samples[0]!["SmapsAfter"] = "Rss: 200 kB\n";
        Assert.Throws<InvalidDataException>( ( ) => MeasurementGates.Memory( samples ) );
    }
}
