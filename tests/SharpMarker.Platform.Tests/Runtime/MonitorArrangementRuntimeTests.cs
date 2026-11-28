using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class MonitorArrangementRuntimeTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AnAmbiguousHotplugRemovesTheExistingHostAndReconnectRestoresItsPage( bool toolbarOnAmbiguousMonitor )
    {
        using var fixture = new RuntimeFixture( outputs:
        [
            new( 105, "wl_output", 4, new( "A", 400, 240, 0, 0, 400, 240 ) { Model = "Primary" } ),
            new( 106, "wl_output", 4, new( "B", 400, 240, 400, 0, 400, 240 ) ),
            new( 107, "zxdg_output_manager_v1", 3 )
        ], outputName: "A", arrange: ChooseUnambiguous );

        var controller = fixture.Controller;
        var config = controller.State.Config;
        controller.ApplyConfiguration( config with { Overlay = config.Overlay with { PagePerMonitor = true } } );
        var first = controller.ActivePage;
        controller.Execute( CommandNames.NewScene );
        var second = controller.ActivePage;
        controller.BindView( "primary", first );
        controller.BindView( "secondary", second );
        controller.ShowPage( first );
        fixture.Pump( );
        Assert.Equal( second, Assert.Single( fixture.Runtime.OtherMonitorViews ).Page );
        if ( toolbarOnAmbiguousMonitor )
        {
            fixture.Runtime.FocusOutput( true );
            fixture.Pump( );
            Assert.Equal( second, controller.ActivePage );
        }

        fixture.Server.AnnounceGlobal( new( 108, "wl_output", 4, new( "C", 400, 240, 800, 0, 400, 240 ) ) );
        fixture.Flush( );
        Assert.Equal( 1, fixture.Runtime.MonitorCount );
        Assert.Empty( fixture.Runtime.OtherMonitorViews );
        Assert.Equal( "A", fixture.Runtime.CaptureGeometry.Name );
        Assert.Equal( first, controller.ActivePage );
        Assert.Equal( second, controller.ViewPage( "secondary" ) );
        Assert.Contains( "surface destroyed B", fixture.Server.Requests );

        fixture.Server.RemoveGlobal( 108 );
        fixture.Flush( );
        Assert.Equal( 2, fixture.Runtime.MonitorCount );
        Assert.Equal( second, Assert.Single( fixture.Runtime.OtherMonitorViews ).Page );
        Assert.False( fixture.Runtime.ExitRequested );
        Assert.Null( fixture.Server.Failure );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AChangedRoleKeepsItsBoundPageWithoutReplacingTheHost( bool toolbarOnChangedMonitor )
    {
        using var fixture = new RuntimeFixture( outputs:
        [
            new( 105, "wl_output", 4, new( "A", 400, 240, 0, 0, 400, 240 ) ),
            new( 106, "wl_output", 4, new( "B", 400, 240, 400, 0, 400, 240 ) ),
            new( 107, "zxdg_output_manager_v1", 3 )
        ], outputName: "A", arrange: monitors =>
        {
            var role = monitors.Any( monitor => monitor.Name == "C" ) ? "replacement" : "secondary";

            return new( [new( 105, "primary" ), new( 106, role )] );
        } );

        var controller = fixture.Controller;
        var config = controller.State.Config;
        controller.ApplyConfiguration( config with { Overlay = config.Overlay with { PagePerMonitor = true } } );
        var first = controller.ActivePage;
        controller.Execute( CommandNames.NewScene );
        var second = controller.ActivePage;
        controller.Execute( CommandNames.NewScene );
        var third = controller.ActivePage;
        controller.BindView( "primary", first );
        controller.BindView( "secondary", second );
        controller.BindView( "replacement", third );
        controller.ShowPage( first );
        fixture.Pump( );
        if ( toolbarOnChangedMonitor )
        {
            fixture.Runtime.FocusOutput( true );
            fixture.Pump( );
            Assert.Equal( second, controller.ActivePage );
        }

        fixture.Server.AnnounceGlobal( new( 108, "wl_output", 4, new( "C", 400, 240, 800, 0, 400, 240 ) ) );
        fixture.Flush( );
        Assert.Equal( 2, fixture.Runtime.MonitorCount );
        Assert.Equal( toolbarOnChangedMonitor ? third : first, controller.ActivePage );
        Assert.Equal( toolbarOnChangedMonitor ? first : third, Assert.Single( fixture.Runtime.OtherMonitorViews ).Page );
        Assert.Equal( second, controller.ViewPage( "secondary" ) );
        Assert.Equal( third, controller.ViewPage( "replacement" ) );
        Assert.DoesNotContain( "surface destroyed B", fixture.Server.Requests );
        Assert.Null( fixture.Server.Failure );
    }

    /// <summary>
    /// The toolbar's monitor leaves while the pointer rests on the other, and the toolbar moves there as its monitor departs. The owner
    /// loop then waits as before: the rest is over, and no deadline is left at zero once it would have ended.
    /// </summary>
    [Fact]
    public void AToolbarMovedByADepartureToTheRestedMonitorLeavesTheLoopWaiting( )
    {
        using var fixture = new RuntimeFixture( outputs:
        [
            new( 105, "wl_output", 4, new( "A", 400, 240, 0, 0, 400, 240 ) { Model = "Primary" } ),
            new( 106, "wl_output", 4, new( "B", 400, 240, 400, 0, 400, 240 ) ),
            new( 107, "zxdg_output_manager_v1", 3 )
        ], outputName: "A", arrange: ChooseUnambiguous );

        fixture.Runtime.FocusOutput( true );
        fixture.Pump( );
        Assert.Equal( 2, fixture.Runtime.MonitorCount );

        fixture.Server.EnterPointer( 200, 150, "A" );
        fixture.Flush( );
        fixture.Server.AnnounceGlobal( new( 108, "wl_output", 4, new( "C", 400, 240, 800, 0, 400, 240 ) ) );
        fixture.Flush( );
        Assert.Equal( 1, fixture.Runtime.MonitorCount );
        Assert.Equal( "A", fixture.Runtime.CaptureGeometry.Name );

        fixture.Clock.Advance( TimeSpan.FromSeconds( 1 ) );
        fixture.Pump( );
        fixture.Runtime.Step( fixture.Queue, _ => { }, TimeSpan.FromSeconds( 5 ) );

        Assert.NotEqual( 0, fixture.Runtime.LastPollMilliseconds );
        Assert.Null( fixture.Server.Failure );
    }

    private static MonitorArrangement ChooseUnambiguous( ImmutableArray<ConnectedMonitor> monitors )
    {
        var primary = Assert.Single( monitors, monitor => monitor.Name == "A" );
        var secondary = monitors
            .Where( monitor => monitor.Make == "Fake" && monitor.Model == "Monitor" )
            .ToArray( );
        var taking = ImmutableArray.Create( new MonitorTaking( primary.Id, "primary" ) );
        if ( secondary is [var only] )
        {
            taking = taking.Add( new( only.Id, "secondary" ) );
        }

        return new( taking );
    }
}
