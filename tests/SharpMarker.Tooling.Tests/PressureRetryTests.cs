using System.Text.Json.Nodes;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class PressureRetryTests
{
    [Theory]
    [InlineData( 15, 4, true )]
    [InlineData( 16, 1, false )]
    [InlineData( 1, 5, false )]
    [InlineData( 1, -1, false )]
    public async Task QuietMachineRequiresBothStrictThresholdsAndRefusesUnavailablePressure( double load, double pressure, bool quiet )
    {
        var sample = JsonNode.Parse( """
                                     {"load1":0,"cpus":32,"psi":{"cpu":{"some":{"avg10":0}},"io":{},"memory":{}}}
                                     """ )!.AsObject( );

        sample["load1"] = load;
        sample["psi"]!["cpu"]!["some"]!["avg10"] = pressure;
        if ( pressure < 0 )
        {
            sample["psi"]!["cpu"] = new JsonObject( );
        }

        if ( quiet )
        {
            var result = await MachinePressure.WaitForQuiet( TimeSpan.Zero, ( ) => sample, TestContext.Current.CancellationToken );
            Assert.Same( sample, result );
        }
        else
        {
            await Assert.ThrowsAsync<IOException>( ( ) => MachinePressure.WaitForQuiet( TimeSpan.Zero, ( ) => sample, TestContext.Current.CancellationToken ) );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void RealSampleIncludesAllPressureKindsAndPositiveCpuCount( )
    {
        var sample = MachinePressure.Sample( );
        Assert.Equal( new[] { "cpu", "io", "memory" }, sample["psi"]!
            .AsObject( )
            .Select( pair => pair.Key ) );

        Assert.True( sample["cpus"]!.GetValue<int>( ) > 0 );
        Assert.NotNull( sample["at_utc"] );
    }

    [Fact]
    public async Task RetryPreservesInterruptedAndFailedEvidenceAndOnlyRetriesBarrierTimeoutOnce( )
    {
        using var work = new Workspace( );
        var folder = Path.Combine( work.Root, "run" );
        Directory.CreateDirectory( folder );
        File.WriteAllText( Path.Combine( folder, "partial" ), "old evidence" );
        var calls = 0;
        await MeasurementRetry.Run( folder, ( path, _ ) =>
        {
            calls++;
            File.WriteAllText( Path.Combine( path, "evidence" ), calls.ToString( System.Globalization.CultureInfo.InvariantCulture ) );
            if ( calls == 1 )
            {
                throw new PointerBarrierTimeout( "backlog" );
            }

            return Task.CompletedTask;
        }, TestContext.Current.CancellationToken );

        Assert.Equal( 2, calls );
        Assert.Equal( "old evidence", File.ReadAllText( Path.Combine( folder + ".interrupted-1", "partial" ) ) );
        Assert.Equal( "1", File.ReadAllText( Path.Combine( folder + ".failed-attempt-1", "evidence" ) ) );
        Assert.Equal( "2", File.ReadAllText( Path.Combine( folder, "evidence" ) ) );
        await Assert.ThrowsAsync<InvalidDataException>( ( ) => MeasurementRetry.Run( folder,
            ( _, _ ) => throw new InvalidDataException( "Not a barrier" ), TestContext.Current.CancellationToken ) );
    }
}
