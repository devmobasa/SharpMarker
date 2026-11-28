using SharpMarker.TestSupport;
namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class IdleLoopAllocationTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void SettledTwoMonitorStepsAndDeadlinesAllocateNothing( bool pinned )
    {
        var arrangements = 0;
        using var fixture = new RuntimeFixture( outputs:
        [
            new( 105, "wl_output", 4, new( "A", 400, 240, 0, 0, 400, 240 ) ),
            new( 106, "wl_output", 4, new( "B", 400, 240, 400, 0, 400, 240 ) ),
            new( 107, "zxdg_output_manager_v1", 3 )
        ], outputName: "A", arrange: monitors =>
        {
            arrangements++;

            return new( [.. monitors.Select( monitor => new MonitorTaking( monitor.Id, monitor.Name! ) )] ) { ToolbarRole = pinned ? "A" : null };
        } );

        Assert.Equal( 2, fixture.Runtime.MonitorCount );
        Settle( fixture );
        Action<int> handle = static _ => { };

        for ( var index = 0; index < 100; index++ )
        {
            fixture.Controller.NextDelay( );
            fixture.Runtime.Step( fixture.Queue, handle, TimeSpan.Zero );
        }

        Assert.Null( fixture.Controller.NextDelay( ) );
        Assert.True( fixture.Runtime.HasActivated );
        Assert.False( fixture.Runtime.ExitRequested );
        var choices = arrangements;
        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < 100; index++ )
        {
            fixture.Controller.NextDelay( );
        }

        var deadlineBytes = GC.GetAllocatedBytesForCurrentThread( ) - before;
        before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < 100; index++ )
        {
            fixture.Runtime.Step( fixture.Queue, handle, TimeSpan.Zero );
        }

        var stepBytes = GC.GetAllocatedBytesForCurrentThread( ) - before;
        Assert.Multiple( ( ) => Assert.Equal( 0, deadlineBytes ), ( ) => Assert.Equal( 0, stepBytes ) );
        Assert.Equal( choices, arrangements );

        // A genuine topology change still asks the arrangement and joins the new monitor.
        fixture.Server.AnnounceGlobal( new( 108, "wl_output", 4, new( "C", 400, 240, 800, 0, 400, 240 ) ) );
        fixture.Flush( );
        Assert.Equal( 3, fixture.Runtime.MonitorCount );
        Assert.True( arrangements > choices );
        Assert.Null( fixture.Server.Failure );
    }

    [Theory]
    [InlineData( null, -1 )]
    [InlineData( -1L, 0 )]
    [InlineData( 0L, 0 )]
    [InlineData( 1L, 1 )]
    [InlineData( 50_001L, 6 )]
    [InlineData( long.MaxValue, int.MaxValue )]
    public void IdlePollPreservesAbsentExpiredAndRoundedUpDeadlines( long? ticks, int expected )
    {
        using var fixture = new RuntimeFixture( );
        Settle( fixture );
        Assert.Null( fixture.Controller.NextDelay( ) );
        Assert.True( fixture.Queue.Post( 1 ) );
        var delay = ticks is { } value ? TimeSpan.FromTicks( value ) : ( TimeSpan? ) null;
        fixture.Runtime.Step( fixture.Queue, static _ => { }, delay );

        Assert.Equal( expected, fixture.Runtime.LastPollMilliseconds );
    }

    private static void Settle( RuntimeFixture fixture )
    {
        fixture.Clock.Advance( TimeSpan.FromSeconds( 7 ) );
        fixture.Controller.Handle( new Tick( fixture.Clock.GetTimestamp( ) ) );
        fixture.Clock.Advance( TimeSpan.FromMilliseconds( 300 ) );
        fixture.Controller.Handle( new Tick( fixture.Clock.GetTimestamp( ) ) );
        fixture.Pump( );
    }
}
