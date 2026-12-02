using System.Text.Json.Nodes;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class CampaignTests
{
    private static JsonObject Run( string mode, double callback, double render ) => new( )
    {
        ["mode"] = mode,
        ["shapes"] = 200,
        ["cadence_eligible"] = true,
        ["gestures"] = new JsonObject
        {
            ["toolbar"] = new JsonObject
            {
                ["callback_intervals"] = new JsonObject { ["p95_ms"] = callback },
                ["render_times"] = new JsonObject { ["p95_ms"] = render }
            }
        }
    };

    [Fact]
    public void AlternatingModesRequireAnEvenCountAndAtLeastFiveOfEach( )
    {
        Assert.Equal( Enumerable
            .Range( 0, 10 )
            .Select( index => index % 2 == 0 ? "integer" : "fractional" ), CampaignReceipts.Modes( 10 ) );

        foreach ( var count in new[] { 0, 8, 11 } )
        {
            Assert.Throws<ArgumentException>( ( ) => CampaignReceipts.Modes( count ) );
        }
    }

    [Fact]
    public void ScalingUsesTheMedianOfEachRunsWorstP95AndExcludesBadInjection( )
    {
        var runs = new JsonArray( CampaignReceipts
            .Modes( 10 )
            .Select( mode => ( JsonNode ) Run( mode, mode == "integer" ? 10 : 11, 1 ) )
            .ToArray( ) );

        Assert.Equal( "fractional", CampaignReceipts
            .Scaling( runs )["suggested_mode"]!.GetValue<string>( ) );

        foreach ( var run in runs.Where( run => run!["mode"]!.GetValue<string>( ) == "fractional" ) )
        {
            run!["gestures"]!["toolbar"]!["render_times"]!["p95_ms"] = 1.01;
        }

        Assert.Equal( "integer", CampaignReceipts
            .Scaling( runs )["suggested_mode"]!.GetValue<string>( ) );

        runs[0]!["cadence_eligible"] = false;
        runs[0]!["gestures"] = new JsonObject( );
        var incomplete = CampaignReceipts.Scaling( runs );
        Assert.Null( incomplete["suggested_mode"] );
        Assert.Equal( 1, incomplete["excluded_runs"]!.GetValue<int>( ) );
        Assert.True( incomplete["owner_confirmation_required"]!.GetValue<bool>( ) );
    }

    [Fact]
    public void ExplicitNullEligibilityIsIneligibleWhileAMissingFieldStaysEligibleLikePython( )
    {
        var runs = new JsonArray( CampaignReceipts
            .Modes( 12 )
            .Select( mode => ( JsonNode ) Run( mode, 10, 1 ) )
            .ToArray( ) );

        runs[0]!
            .AsObject( )
            .Remove( "cadence_eligible" );

        var missing = CampaignReceipts.Scaling( runs );

        runs[1]!["cadence_eligible"] = null;

        var explicitNull = CampaignReceipts.Scaling( runs );

        Assert.Equal( 0, missing["excluded_runs"]!.GetValue<int>( ) );
        Assert.Equal( 1, explicitNull["excluded_runs"]!.GetValue<int>( ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task BinaryIdentityRefusesAnotherRevisionAndCleanlinessIncludesUntrackedFiles( )
    {
        using var work = new Workspace( );
        var binary = work.Write( "app", "#!/bin/sh\nprintf 'Wayscriber 0.1.0+" + new string( 'a', 40 ) + "\\n'\n" );
        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( binary, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }

        var identity = await MeasurementProvenance.BinaryIdentity( binary, new string( 'a', 40 ), TestContext.Current.CancellationToken );
        Assert.Equal( new string( 'a', 40 ), identity["binary_source_commit"]!.GetValue<string>( ) );
        await Assert.ThrowsAsync<ArgumentException>( ( ) => MeasurementProvenance.BinaryIdentity( binary, new string( 'b', 40 ),
            TestContext.Current.CancellationToken ) );

        Assert.Equal( 0, (await ToolProcess.Run( "git", ["init", "--quiet", work.Root], cancellation: TestContext.Current.CancellationToken )).ExitCode );
        await Assert.ThrowsAsync<ArgumentException>( ( ) => MeasurementProvenance.RequireClean( work.Root, TestContext.Current.CancellationToken ) );
    }
}
