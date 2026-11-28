using System.Text.Json.Nodes;
using SharpMarker.Proofs.Measurements;

namespace SharpMarker.Proofs.Tests;

public sealed class ViewFrameReceiptTests
{
    [Fact]
    public void SettleIsSeparateFromTransientAndUsesOneMaximumPerRun( )
    {
        JsonNode?[] values = [Settle( 2, 35 ), Settle( 1, 11 ), Settle( 0, null )];

        var actual = ViewRegression.SettleStatistics( values );

        Assert.Equal( [35, 11], actual["maximum_ms_per_run"]!
            .AsArray( )
            .Select( maximum => maximum!.GetValue<double>( ) ) );

        Assert.Equal( 23, actual["median_maximum_ms"]!.GetValue<double>( ) );
        Assert.Equal( 2, actual["measured_runs"]!.GetValue<int>( ) );
        Assert.Equal( 1, actual["no_settle_frame_runs"]!.GetValue<int>( ) );
    }

    [Fact]
    public void RunsWithoutASettleFrameHaveNoMedian( )
    {
        var actual = ViewRegression.SettleStatistics( [Settle( 0, null ), new JsonObject( )] );

        Assert.Null( actual["median_maximum_ms"] );
        Assert.Equal( 2, actual["no_settle_frame_runs"]!.GetValue<int>( ) );
    }

    [Fact]
    public void TheReceiptExcludesWarmupSettleAndFramesOutsideTheGesture( )
    {
        var trace = string.Join( '\n', "[view-frame 12:00:00.000000] path=cached-skia transient=True",
            "[view-frame 12:00:01.000000] path=cached-bands ratio=1.100000 bands=4 sharp_estimate_ms= transient=True",
            "[baseline 12:00:01.000000] render_ms=4.0 transient=1", "[view-frame 12:00:01.500000] path=sharp-full transient=False",
            "[view-frame 12:00:02.000000] path=ratio-1-blit ratio=1.000000 bands=4 transient=True",
            "[view-frame 12:00:03.000000] path=cached-skia transient=True" );

        var frames = ViewRegression.ViewFrames( trace, 43201, 43202 );

        Assert.Equal( ["cached-bands", "ratio-1-blit"], frames.Select( frame => frame["path"] ) );
        Assert.Equal( "", frames[0]["sharp_estimate_ms"] );
        Assert.Equal( "4", frames[1]["bands"] );
    }

    private static JsonObject Settle( int samples, double? maximum ) => new( )
    {
        ["settle_window"] = new JsonObject { ["render_times"] = new JsonObject { ["samples"] = samples, ["max_ms"] = maximum } }
    };
}
