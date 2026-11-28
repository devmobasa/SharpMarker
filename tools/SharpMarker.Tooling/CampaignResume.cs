using System.Text.Json.Nodes;
using static SharpMarker.Tooling.ReceiptValues;

namespace SharpMarker.Tooling;

public sealed record PreparedMeasurement( string Binary, string Pointer, string Probe, JsonObject Metadata, JsonArray Runs );

/// <summary>Resuming retains original evidence and accepts only complete runs in the original order.</summary>
public static class CampaignResume
{
    public static JsonArray ReadRuns( string output, string monitor, IReadOnlyList<string> sequence, JsonObject metadata )
    {
        var results = new JsonArray( );
        var missing = false;
        foreach ( var count in new[] { 200, 10000 } )
        {
            for ( var index = 0; index < sequence.Count; index++ )
            {
                var mode = sequence[index];
                var folder = Path.Combine( output, $"shapes-{count}-{index + 1:00}-{mode}" );
                if ( !Directory.Exists( folder ) )
                {
                    missing = true;

                    continue;
                }

                var path = Path.Combine( folder, PathNames.ResultsJson );
                if ( missing || !File.Exists( path ) )
                {
                    throw new InvalidDataException( "Resume requires a complete contiguous run prefix; preserve incomplete evidence at " + folder );
                }

                var run = ReadObject( path );
                ValidateRun( run, monitor, count, mode, metadata );
                run[PropertyNames.Mode] = mode;
                results.Add( run );
            }
        }

        var indexedPath = Path.Combine( output, PathNames.RunsJson );
        if ( File.Exists( indexedPath ) )
        {
            var indexed = JsonNode
                              .Parse( File.ReadAllText( indexedPath ) )
                              ?.AsArray( ) ??
                          throw new InvalidDataException( "Missing campaign index." );

            if ( indexed.Count > results.Count ||
                 indexed
                     .Where( ( run, index ) => !JsonNode.DeepEquals( run, results[index] ) )
                     .Any( ) )
            {
                throw new InvalidDataException( "Indexed results disagree with original per-run receipts." );
            }
        }

        return results;
    }

    private static void ValidateRun( JsonObject run, string monitor, int count, string mode, JsonObject metadata )
    {
        var gestures = run[PropertyNames.Gestures]
            ?.AsObject( );

        var expected = BaselineGestures
            .Ordinary.Concat( ["zoom", "pan"] )
            .ToHashSet( StringComparer.Ordinal );

        var provenance = new[] { ProtocolNames.RewriteCommit, ProtocolNames.BinarySha256, ProtocolNames.WorkingTreeDiffSha256, ProtocolNames.FinishedToolbar };
        if ( !Flag( run[PropertyNames.Complete] ) ||
             !Flag( run[ProtocolNames.PhysicalDisplay] ) ||
             Text( run[PropertyNames.Application] ) != TokenNames.Next ||
             Text( run[PropertyNames.Output]?[PropertyNames.Name] ) != monitor ||
             Number( run[PropertyNames.Shapes] ) != count ||
             run[PropertyNames.Fractional] is null ||
             Flag( run[PropertyNames.Fractional] ) != (mode == TokenNames.Fractional) ||
             gestures is null ||
             !expected.SetEquals( gestures.Select( pair => pair.Key ) ) ||
             provenance.Any( key => metadata[key] is null || !JsonNode.DeepEquals( run[key], metadata[key] ) ) )
        {
            throw new InvalidDataException( "Run is incomplete or does not match the original campaign." );
        }
    }

    public static async Task<PreparedMeasurement> Load( string output, string monitor, IReadOnlyList<string> sequence, string revision, bool finishedToolbar,
        CancellationToken cancellation )
    {
        var metadata = ReadObject( Path.Combine( output, PathNames.BuildJson ) );
        if ( Text( metadata[ProtocolNames.RewriteCommit] ) != revision ||
             Flag( metadata[ProtocolNames.FinishedToolbar] ) != finishedToolbar ||
             Number( metadata[ProtocolNames.RunsPerScene] ) != sequence.Count )
        {
            throw new ArgumentException( "Resume must retain the original revision, run count and toolbar setting." );
        }

        var binary = Path.Combine( output, PathNames.Native, PathNames.SharpMarkerApp );
        var pointer = Path.Combine( output, PathNames.Input, PathNames.Vptr );
        var probe = Path.Combine( output, PathNames.Probe, PathNames.SharpMarkerOverlayProbeDll );
        await MeasurementProvenance
            .BinaryIdentity( binary, revision, cancellation )
            .ConfigureAwait( false );

        MeasurementProvenance.RequireMeasurementBinary( binary );
        foreach ( var (path, key) in new[]
                 {
                     (binary, ProtocolNames.BinarySha256), (pointer, ProtocolNames.PointerSha256), (probe, ProtocolNames.ProbeSha256)
                 } )
        {
            if ( metadata[key] is null || MeasurementProvenance.HashFile( path ) != Text( metadata[key] ) )
            {
                throw new ArgumentException( "Prepared binary or helper changed; do not mix campaign evidence: " + key );
            }
        }

        if ( !JsonNode.DeepEquals( metadata[ProtocolNames.NativeBundleSha256], HarnessPreparation.BundleHashes( binary ) ) ||
             !JsonNode.DeepEquals( metadata[ProtocolNames.ProbeBundleSha256], HarnessPreparation.BundleHashes( probe ) ) )
        {
            throw new ArgumentException( "Prepared native libraries or seed-probe dependencies changed; do not mix campaign evidence." );
        }

        return new( binary, pointer, probe, metadata, ReadRuns( output, monitor, sequence, metadata ) );
    }

    /// <summary>Like the Python runner, every resume appends an event and keeps the earlier ones.</summary>
    public static async Task RecordResume( string output, int completedRuns, JsonObject metadata, JsonObject harness, CancellationToken cancellation = default )
    {
        var path = Path.Combine( output, LocalNames.ResumeEventsJson );
        var events = File.Exists( path )
            ? JsonNode
                  .Parse( await File
                      .ReadAllTextAsync( path, cancellation )
                      .ConfigureAwait( false ) )
                  ?.AsArray( ) ??
              throw new InvalidDataException( "Invalid resume event log." )
            : new JsonArray( );

        events.Add( new JsonObject
        {
            [LocalNames.ResumedAtUtc] = DateTime.UtcNow.ToString( LocalNames.YyyyMMDdTHHMmSsZ, System.Globalization.CultureInfo.InvariantCulture ),
            [LocalNames.CompletedRunsBeforeResume] = completedRuns,
            [ProtocolNames.BinarySha256] = metadata[ProtocolNames.BinarySha256]
                ?.DeepClone( ),
            [ProtocolNames.MeasurementHarnessSha256] = harness.DeepClone( ),
            [ProtocolNames.SmtoolRevision] = ToolRevision.Current
        } );

        await PhysicalMeasurement
            .WriteReceipt( path, events, cancellation )
            .ConfigureAwait( false );
    }

    internal static JsonObject ReadObject( string path ) => JsonNode
                                                                .Parse( File.ReadAllText( path ) )
                                                                ?.AsObject( ) ??
                                                            throw new InvalidDataException( "Missing receipt: " + Path.GetFileName( path ) );
}

file static class LocalNames
{
    internal const string CompletedRunsBeforeResume = "completed_runs_before_resume";

    internal const string ResumedAtUtc = "resumed_at_utc";

    internal const string ResumeEventsJson = "resume-events.json";

    internal const string YyyyMMDdTHHMmSsZ = "yyyy-MM-dd'T'HH:mm:ss'Z'";
}
