using System.Text.Json.Nodes;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class RecordedGateTests
{
    [Fact]
    public void RecordedPostSharpMemorySweepMatchesPythonRetentionStatistics( )
    {
        var samples = ( JsonArray ) JsonNode.Parse( File.ReadAllText( Fixture( "memory-samples.json" ) ) )!;
        var expected = JsonNode.Parse( File.ReadAllText( Fixture( "memory-expected.json" ) ) );

        JsonProof.Equal( expected, MeasurementGates.Memory( samples ) );
    }

    [Fact]
    public void RecordedFiveRunPhase5SweepMatchesPythonMetricsWithSeparateViewSettleCounts( )
    {
        var runs = ( JsonArray ) JsonNode.Parse( File.ReadAllText( Fixture( "phase5-runs.json" ) ) )!;
        var expected = JsonNode.Parse( File.ReadAllText( Fixture( "phase5-expected.json" ) ) );

        JsonProof.Equal( expected, MeasurementGates.Phase5( runs ) );
    }

    private static string Fixture( string name ) => Path.Combine( AppContext.BaseDirectory, "Fixtures", name );
}
