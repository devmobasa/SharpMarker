using System.Globalization;
using SharpMarker.TestSupport;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class MotionFlowTests
{
    [Fact]
    public async Task NoThirdMotionIsSentUntilAnAcknowledgementAndPartialLinesAreRetained( )
    {
        using var work = new Workspace( );
        var log = work.Write( "acks", "" );
        var sent = new List<string>( );
        var flow = new MotionFlow( ( command, _ ) =>
        {
            sent.Add( command );

            return Task.CompletedTask;
        }, log, ( ) => { } );

        await flow.Send( "warp 1 2", TestContext.Current.CancellationToken );
        await flow.Send( "scroll 1", TestContext.Current.CancellationToken );
        Assert.Equal( 2, flow.Outstanding );
        var third = flow.Send( "warp 3 4", TestContext.Current.CancellationToken );
        Assert.Equal( 2, sent.Count );
        await File.AppendAllTextAsync( log, "ack 1 100 ", TestContext.Current.CancellationToken );
        Assert.Equal( 2, flow
            .Receipt( )["backlog_at_end"]!.GetValue<int>( ) );

        var micros = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds( ) * 1000;
        await File.AppendAllTextAsync( log, micros.ToString( CultureInfo.InvariantCulture ) + "\n", TestContext.Current.CancellationToken );
        await third.WaitAsync( TimeSpan.FromSeconds( 1 ), TestContext.Current.CancellationToken );

        Assert.Equal( 3, sent.Count );
        Assert.Equal( 2, flow.Outstanding );
        Assert.All( sent, command => Assert.StartsWith( "ack ", command ) );
        Assert.Throws<PointerBarrierTimeout>( flow.Reset );
    }

    [Theory]
    [InlineData( 1, true )]
    [InlineData( 20, false )]
    public async Task SlowInjectionIsExcludedAndSuccessfulResetClearsGestureSamples( int latency, bool eligible )
    {
        using var work = new Workspace( );
        var log = work.Write( "acks", "" );
        var clock = new ManualTimeProvider( timestamp: 0, utcNow: DateTimeOffset.FromUnixTimeSeconds( 1 ), systemTime: new( UtcNow: false ) );
        var flow = new MotionFlow( ( _, _ ) => Task.CompletedTask, log, ( ) => { }, clock );

        await flow.Send( "warp 1 2", TestContext.Current.CancellationToken );
        File.AppendAllText( log, $"ack 1 0 {1000000 + latency * 1000}\n" );
        var receipt = flow.Receipt( );

        Assert.Equal( eligible, receipt["cadence_eligible"]!.GetValue<bool>( ) );
        Assert.Equal( latency, receipt["p95_ms"]!.GetValue<double>( ), precision: 8 );
        flow.Reset( );
        Assert.Equal( 0, flow
            .Receipt( )["samples"]!.GetValue<int>( ) );
    }

    [Fact]
    public async Task DeadlineGrowsWithBacklogAgeButNeverExceedsTenSeconds( )
    {
        using var work = new Workspace( );
        var clock = new ManualTimeProvider( timestamp: 0, utcNow: DateTimeOffset.FromUnixTimeSeconds( 1 ), systemTime: new( UtcNow: false ) );
        var flow = new MotionFlow( ( _, _ ) => Task.CompletedTask, work.Write( "acks", "" ), ( ) => { }, clock );

        await flow.Send( "warp 1 2", TestContext.Current.CancellationToken );
        Assert.Equal( 3, flow.BarrierSeconds );
        clock.Advance( TimeSpan.FromSeconds( 4 ) );
        Assert.Equal( 6, flow.BarrierSeconds );
        clock.Advance( TimeSpan.FromSeconds( 100 ) );
        Assert.Equal( 10, flow.BarrierSeconds );
        Assert.False( flow
            .Receipt( )["cadence_eligible"]!.GetValue<bool>( ) );
    }
}
