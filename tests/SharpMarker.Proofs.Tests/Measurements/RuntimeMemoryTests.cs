using System.Text.Json.Nodes;
using SharpMarker.Proofs.Measurements;

namespace SharpMarker.Proofs.Tests;

public sealed class RuntimeMemoryTests
{
    [Fact]
    public void PassingGatesLetTheMeasurementSucceed( )
    {
        RuntimeMemory.RequireGates( [Scene( 200, 1, idle: false, passed: true ), Scene( 200, 1, idle: true, passed: true )] );
    }

    [Fact]
    public void AFailedGateFailsTheMeasurementAndNamesTheScene( )
    {
        var failure = Assert.Throws<ProofFailure>( ( ) => RuntimeMemory.RequireGates( [
            Scene( 200, 1, idle: false, passed: true ), Scene( 10_000, 2, idle: false, passed: false, "anonymous_rss_kib: retention exceeds gate" )
        ] ) );

        Assert.Contains( "10000 shapes, run 2: anonymous_rss_kib: retention exceeds gate", failure.Message, StringComparison.Ordinal );
        Assert.DoesNotContain( "200 shapes", failure.Message, StringComparison.Ordinal );
    }

    private static JsonObject Scene( int shapes, int run, bool idle, bool passed, params string[] failures ) => new( )
    {
        ["shapes"] = shapes,
        ["run"] = run,
        ["idle"] = idle,
        ["gate"] = new JsonObject { ["passed"] = passed, ["failures"] = new JsonArray( [.. failures.Select( failure => JsonValue.Create( failure ) )] ) }
    };
}
