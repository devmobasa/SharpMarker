using System.Text.Json.Nodes;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class TraceTests
{
    [Fact]
    public void RecordedToolbarTraceMatchesThePythonReceiptWithinOneNanosecond( )
    {
        var fixture = JsonNode.Parse( File.ReadAllText( Path.Combine( AppContext.BaseDirectory, "Fixtures/toolbar-expected.json" ) ) )!;
        var text = File.ReadAllText( Path.Combine( AppContext.BaseDirectory, "Fixtures/toolbar.trace" ) );
        var actual = WaylandTrace.Analyze( text, fixture["surface"]!.GetValue<int>( ), fixture["start"]!.GetValue<double>( ),
            fixture["end"]!.GetValue<double>( ), fixture["width"]!.GetValue<int>( ), fixture["height"]!.GetValue<int>( ) );

        JsonProof.Equal( fixture["result"], actual );
    }

    [Fact]
    public void DamageIsClippedUnionedAndAttachedToItsTargetCommit( )
    {
        var trace = """
                    [11:59:59.999] -> wl_surface#3.damage_buffer(-2, -2, 12, 12)
                    [12:00:00.001] -> wl_surface#4.damage_buffer(0, 0, 100, 100)
                    [12:00:00.002] -> wl_surface#4.commit()
                    [12:00:00.010] -> wl_surface#3.damage_buffer(5, 5, 10, 10)
                    [12:00:00.020] -> wl_surface#3.frame(new id wl_callback#8)
                    [12:00:00.020] -> wl_surface#3.commit()
                    [12:00:00.030] wl_callback#8.done(10)
                    [12:00:00.031] wl_callback#9.done(10)
                    """;

        var actual = WaylandTrace.Analyze( trace, 3, 43200, 43201, 100, 100 );
        Assert.Equal( 1, actual["commits"]!.GetValue<int>( ) );
        Assert.Equal( 1, actual["frame_callbacks"]!.GetValue<int>( ) );
        Assert.Equal( 175, actual["damage_p95_px"]!.GetValue<long>( ) );
        Assert.Null( actual["commit_intervals"]!["p95_ms"] );
    }

    [Fact]
    public void FullDamageCannotOverflowAndPhysicalRefreshControlsTheIntervalThreshold( )
    {
        var trace = """
                    [12:00:00.000] -> wl_surface#3.commit()
                    [12:00:00.010] -> wl_surface#3.damage_buffer(0, 0, 2147483647, 2147483647)
                    [12:00:00.020] -> wl_surface#3.commit()
                    [12:00:00.050] -> wl_surface#3.commit()
                    """;

        var sixty = WaylandTrace.Analyze( trace, 3, 43200, 43201, 100, 100 );
        var fast = WaylandTrace.Analyze( trace, 3, 43200, 43201, 100, 100,
            1000d / 120 );

        Assert.Equal( 1, sixty["full_damage_commits"]!.GetValue<int>( ) );
        Assert.Equal( 1, sixty["commit_intervals"]!["over_1_5_frame_periods"]!.GetValue<int>( ) );
        Assert.Equal( 2, fast["commit_intervals"]!["over_1_5_frame_periods"]!.GetValue<int>( ) );
    }

    [Fact]
    public void PendingChangedInputStaysEligibleUntilSubmittedAndDuplicatePositionsAreIdle( )
    {
        var pending = TraceStatistics.InputCadence( [new( .001, 1, 1 )], [.052], [.016, .066], 0, .067, 1000d / 60 );
        Assert.Equal( 3, pending["missed_vblanks"]!.GetValue<int>( ) );
        Assert.Equal( 0, pending["idle_vblanks"]!.GetValue<int>( ) );
        var idle = TraceStatistics.InputCadence( [new( .001, 10, 10 ), new( .002, 10, 10 ), new( .039, 11, 10 ), new( .055, 12, 10 )], [.003, .057],
            [.016, .049, .066], 0, .067, 1000d / 60 );

        Assert.Equal( 1, idle["missed_vblanks"]!.GetValue<int>( ) );
        Assert.True( idle["idle_vblanks"]!.GetValue<int>( ) > 0 );
        Assert.Equal( 3, idle["changed_input_events"]!.GetValue<int>( ) );
    }

    [Fact]
    public void FullWireDamageDoesNotBecomeATransientDocumentRepaintAndGcUsesPrecedingFrame( )
    {
        var trace = """
                    [baseline 11:59:59.990] render_ms=1 document_repaints=0 exposure_refreshes=0 transient=0 gen0=4 gen2=1
                    debug: [baseline 12:00:00.010] render_ms=1.2 document_repaints=0 exposure_refreshes=1 transient=1 gen0=7 gen2=2
                    [12:00:00.010] -> wl_surface#3.damage_buffer(0, 0, 100, 100)
                    [12:00:00.011] -> wl_surface#3.commit()
                    debug: [baseline 12:00:00.020] render_ms=3.2 document_repaints=1 exposure_refreshes=0 transient=0 gen0=8 gen2=2
                    [12:00:00.020] -> wl_surface#3.damage_buffer(0, 0, 100, 100)
                    [12:00:00.021] -> wl_surface#3.commit()
                    """;

        var result = WaylandTrace.Analyze( trace, 3, 43200, 43201, 100, 100 );
        Assert.Equal( 2, result["full_damage_commits"]!.GetValue<int>( ) );
        Assert.Equal( 0, result["transient_document_repaints"]!.GetValue<int>( ) );
        Assert.Equal( 1.2, result["transient_render_times"]!["p95_ms"]!.GetValue<double>( ) );
        Assert.Equal( 3.2, result["settle_render_times"]!["p95_ms"]!.GetValue<double>( ) );
        Assert.Equal( 4, result["gc_collections"]!["gen0"]!.GetValue<long>( ) );
        Assert.Equal( 1, result["gc_collections"]!["gen2"]!.GetValue<long>( ) );
    }

    [Fact]
    public void OneCommitCannotInventAnyTimingIntervalSamples( )
    {
        var result = WaylandTrace.Analyze( "[12:00:00.020] -> wl_surface#3.commit()", 3, 43200, 43201, 100, 100 );
        var expected = JsonNode.Parse( """
                                       {"samples":0,"p50_ms":null,"p95_ms":null,"max_ms":null,"over_1_5_frame_periods":0}
                                       """ );

        JsonProof.Equal( expected, result["commit_intervals"] );
        JsonProof.Equal( expected, result["callback_intervals"] );
    }
}
