using System.Text.Json.Nodes;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class CampaignResumeTests
{
    [Fact]
    public void ResumeRecoversOnlyACompleteContiguousPrefixWithoutChangingOriginalReceipts( )
    {
        using var work = new Workspace( );
        var metadata = new JsonObject
        {
            ["rewrite_commit"] = new string( 'a', 40 ),
            ["binary_sha256"] = "original",
            ["working_tree_diff_sha256"] = "clean",
            ["finished_toolbar"] = true
        };

        var receipt = Run( metadata );
        var file = work.Write( "shapes-200-01-integer/results.json", receipt.ToJsonString( ) );
        var before = File.ReadAllBytes( file );
        var resumed = CampaignResume.ReadRuns( work.Root, "DP-1", CampaignReceipts.Modes( 10 ), metadata );
        Assert.Single( resumed );
        Assert.Equal( "integer", resumed[0]!["mode"]!.GetValue<string>( ) );
        Assert.Equal( before, File.ReadAllBytes( file ) );
        Assert.False( File.Exists( Path.Combine( work.Root, "runs.json" ) ) );
    }

    [Fact]
    public async Task EveryResumeAppendsAnEventAndKeepsTheEarlierOnes( )
    {
        using var work = new Workspace( );
        var metadata = new JsonObject { ["binary_sha256"] = "original" };
        var harness = new JsonObject { ["tools/SharpMarker.Tooling/Fixture.cs"] = "hash" };

        await CampaignResume.RecordResume( work.Root, 3, metadata, harness, TestContext.Current.CancellationToken );
        var first = File.ReadAllText( Path.Combine( work.Root, "resume-events.json" ) );
        await CampaignResume.RecordResume( work.Root, 7, metadata, harness, TestContext.Current.CancellationToken );

        var events = JsonNode.Parse( File.ReadAllText( Path.Combine( work.Root, "resume-events.json" ) ) )!.AsArray( );
        Assert.Equal( 2, events.Count );
        JsonProof.Equal( JsonNode.Parse( first )![0], events[0] );
        Assert.Equal( new[] { 3, 7 }, events.Select( item => item!["completed_runs_before_resume"]!.GetValue<int>( ) ) );
        Assert.All( events, item =>
        {
            Assert.Equal( "original", item!["binary_sha256"]!.GetValue<string>( ) );
            Assert.Equal( ToolRevision.Current, item["smtool_revision"]
                ?.GetValue<string>( ) );

            Assert.Matches( "^\\d{4}-\\d{2}-\\d{2}T\\d{2}:\\d{2}:\\d{2}Z$", item["resumed_at_utc"]!.GetValue<string>( ) );
            JsonProof.Equal( harness, item["measurement_harness_sha256"] );
        } );
    }

    internal static JsonObject Run( JsonObject metadata )
    {
        var result = metadata
            .DeepClone( )
            .AsObject( );

        result["complete"] = true;
        result["physical_display"] = true;
        result["application"] = "next";
        result["output"] = new JsonObject { ["name"] = "DP-1" };
        result["shapes"] = 200;
        result["fractional"] = false;
        result["gestures"] = new JsonObject
        {
            ["toolbar"] = new JsonObject( ),
            ["width"] = new JsonObject( ),
            ["stroke"] = new JsonObject( ),
            ["spotlight"] = new JsonObject( ),
            ["zoom"] = new JsonObject( ),
            ["pan"] = new JsonObject( )
        };

        return result;
    }

    [Theory]
    [InlineData( "incomplete" )]
    [InlineData( "different binary" )]
    [InlineData( "different monitor" )]
    [InlineData( "wrong mode" )]
    [InlineData( "missing gesture" )]
    [InlineData( "gap" )]
    [InlineData( "unfinished directory" )]
    [InlineData( "index disagrees" )]
    public void ResumeRefusesMixedOrIncompleteEvidence( string fault )
    {
        using var work = new Workspace( );
        var metadata = new JsonObject
        {
            ["rewrite_commit"] = new string( 'a', 40 ),
            ["binary_sha256"] = "original",
            ["working_tree_diff_sha256"] = "clean",
            ["finished_toolbar"] = true
        };

        var run = Run( metadata );
        switch ( fault )
        {
            case "incomplete":
                run["complete"] = false;

                break;
            case "different binary":
                run["binary_sha256"] = "other";

                break;
            case "different monitor":
                run["output"]!["name"] = "DP-2";

                break;
            case "wrong mode":
                run["fractional"] = true;

                break;
            case "missing gesture":
                run["gestures"]!
                    .AsObject( )
                    .Remove( "zoom" );

                break;
            case "gap":
                work.Write( "shapes-200-03-integer/results.json", run.ToJsonString( ) );

                break;
            case "unfinished directory":
                Directory.CreateDirectory( Path.Combine( work.Root, "shapes-200-02-fractional" ) );

                break;
            case "index disagrees":
                work.Write( "runs.json", "[{\"mode\":\"fractional\"}]" );

                break;
        }

        work.Write( "shapes-200-01-integer/results.json", run.ToJsonString( ) );
        Assert.Throws<InvalidDataException>( ( ) => CampaignResume.ReadRuns( work.Root, "DP-1", CampaignReceipts.Modes( 10 ), metadata ) );
    }
}
