using System.Text.Json.Nodes;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class AttributionTests
{
    [Fact]
    public void WaitingForACompositorCallbackIsNotAnAppMissButLateDispatchIs( )
    {
        const string server = "[1000.0] -> wl_callback#8.done(1)\n[1010.0] -> wl_pointer#7.motion(2, 20.0, 30.0)\n" + "[1067.0] -> wl_callback#9.done(2)";
        const string client = "[1000.0] wl_callback#8.done(1)\n[1010.0] wl_pointer#7.motion(2, 20.0, 30.0)\n" +
                              "[1067.0] wl_callback#9.done(2)\n[1068.0] -> wl_surface#4.commit()";

        var owner = string.Join( '\n', Phase( 1000000, "poll_begin" ), Phase( 1010000, "poll_return" ), Phase( 1010200, "input_start", x: "20", y: "30" ),
            Phase( 1010300, "input_end" ), Phase( 1010400, "poll_begin" ), Phase( 1067000, "poll_return" ), Phase( 1068000, "commit", waiting: false ) );

        var result = CadenceAttribution.Analyze( server, client, owner, 4, 1, 1.08 );
        Assert.True( result["complete"]!.GetValue<bool>( ) );
        Assert.True( result["raw_missed_vblanks"]!.GetValue<int>( ) > 0 );
        Assert.Equal( 0, result["app_attributable_misses"]!.GetValue<int>( ) );
        owner = string.Join( '\n', Phase( 1000000, "poll_begin" ), Phase( 1049000, "poll_return" ), Phase( 1049500, "input_start", x: "20", y: "30" ),
            Phase( 1068000, "commit", waiting: false ) );

        result = CadenceAttribution.Analyze( server, client, owner, 4, 1, 1.08 );
        Assert.True( result["app_attributable_misses"]!.GetValue<int>( ) > 0 );
        Assert.True( result["dispatch_p95_ms"]!.GetValue<double>( ) > 16.67 );
    }

    [Fact]
    public void VoluntarySwitchIdentifiesABlockedWriteWithoutExcusingItsMiss( )
    {
        const string server = "[1000.0] -> wl_callback#8.done(1)\n[1010.0] -> wl_pointer#7.motion(2, 20.0, 30.0)\n" + "[1050.0] -> wl_callback#9.done(2)";
        const string client = "[1000.0] wl_callback#8.done(1)\n[1010.0] wl_pointer#7.motion(2, 20.0, 30.0)\n" +
                              "[1050.0] wl_callback#9.done(2)\n[1051.0] -> wl_surface#4.commit()";

        var owner = string.Join( '\n', Phase( 1000000, "poll_begin" ), Phase( 1010000, "poll_return" ),
            Phase( 1010200, "input_start", waiting: false, x: "20", y: "30" ), Phase( 1010300, "input_end", waiting: false ),
            Phase( 1010400, "render_end", waiting: false, cpu: 1000 ), Phase( 1051000, "commit", waiting: false, cpu: 2000, voluntary: 1 ) );

        var result = CadenceAttribution.Analyze( server, client, owner, 4, 1, 1.08 );

        Assert.True( result["app_attributable_misses"]!.GetValue<int>( ) > 0 );
        Assert.Equal( 1, result["voluntary_context_switches"]!.GetValue<long>( ) );
        Assert.Equal( "render_end", result["blocked_intervals"]![0]!["from"]!.GetValue<string>( ) );
        Assert.Equal( "commit", result["blocked_intervals"]![0]!["to"]!.GetValue<string>( ) );
    }

    [Fact]
    public void MissingServerOrOwnerEvidenceNeverClaimsACompleteMeasurement( )
    {
        Assert.False( CadenceAttribution
            .Analyze( "", "", Phase( 1000000, "poll_begin" ), 4, 1, 1.1 )["complete"]!.GetValue<bool>( ) );

        Assert.False( CadenceAttribution
            .Analyze( "[1000.0] -> wl_callback#8.done(1)", "", "", 4, 1, 1.1 )["complete"]!.GetValue<bool>( ) );
    }

    [Fact]
    public void RecordedServerClientAndOwnerSliceMatchesEveryPythonAttributionMetric( )
    {
        var root = Path.Combine( AppContext.BaseDirectory, "Fixtures" );
        var expected = JsonNode.Parse( File.ReadAllText( Path.Combine( root, "attribution-expected.json" ) ) )!;
        var result = CadenceAttribution.Analyze( File.ReadAllText( Path.Combine( root, "attribution-server.trace" ) ),
            File.ReadAllText( Path.Combine( root, "attribution-client.trace" ) ), File.ReadAllText( Path.Combine( root, "attribution-owner.trace" ) ),
            expected["surface"]!.GetValue<int>( ), expected["start"]!.GetValue<double>( ), expected["end"]!.GetValue<double>( ) );

        JsonProof.Equal( expected["receipt"], result );
    }

    [Fact]
    public void DispatchJustOverOneFrameIsNotHiddenByTheVblankPhase( )
    {
        const string server = "[1000.0] -> wl_callback#8.done(1)\n[1010.0] -> wl_pointer#7.motion(2, 20.0, 30.0)\n" + "[1033.0] -> wl_callback#9.done(2)";
        const string client = "[1000.0] wl_callback#8.done(1)\n[1027.0] wl_pointer#7.motion(2, 20.0, 30.0)\n" +
                              "[1033.0] wl_callback#9.done(2)\n[1028.0] -> wl_surface#4.commit()";

        var owner = string.Join( '\n', Phase( 1000000, "poll_begin" ), Phase( 1027000, "poll_return" ), Phase( 1027500, "input_start", x: "20", y: "30" ),
            Phase( 1028000, "commit", waiting: false ) );

        var result = CadenceAttribution.Analyze( server, client, owner, 4, 1, 1.05 );

        Assert.True( result["app_attributable_misses"]!.GetValue<int>( ) > 0 );
    }

    private static string Phase( long us, string phase, bool waiting = true, string x = "NaN", string y = "NaN", long cpu = 0, long voluntary = 0 ) =>
        $"[owner] us={us} phase={phase} waiting={(waiting ? 1 : 0)} dirty=1 x={x} y={y} cpu_ns={cpu} involuntary=0 voluntary={voluntary} gc_ticks=0";
}
