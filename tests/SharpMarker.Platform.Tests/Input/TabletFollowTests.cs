using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class TabletFollowTests
{
    private const string SelectCommand = "tool.select";

    private const string PenCommand = "tool.pen";

    private const uint AllCapabilities = 7;

    [Theory]
    [InlineData( FingerDrawingMode.Always )]
    [InlineData( FingerDrawingMode.UnlessPenNearby )]
    public void HoverPreservesTheFingerAndTheFirstTipTakesOverAsTheToolbarMoves( FingerDrawingMode mode )
    {
        using var fixture = TwoMonitors( mode );
        fixture.Server.SeatCapabilities( AllCapabilities );
        fixture.Flush( );
        fixture.Flush( );
        fixture.Server.TouchDown( 1, 100, 180, outputName: "A" );
        fixture.Server.TouchMotion( 1, 200, 200 );
        fixture.Pump( );
        Assert.True( fixture.Controller.State.HasPreview );
        fixture.Server.AddTabletTree( );
        fixture.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( fixture.Server.TabletTree );
        fixture.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B" } );
        fixture.Flush( );

        Assert.Contains( fixture.Controller.Build( ), node => node.Key.Owner == "zoom-pill:move-right" );

        Assert.Equal( "A", fixture.Controller.State.ActiveOutputName );
        Assert.True( fixture.Controller.State.HasPreview );
        Assert.Empty( fixture.Controller.State.Scene.Shapes );
        fixture.Server.TabletFrame( tool, new( ) { Down = true } );
        fixture.Flush( );
        Assert.Equal( "B", fixture.Controller.State.ActiveOutputName );
        Assert.NotNull( fixture.Controller.Router.Captured );
        Assert.True( fixture.Controller.State.HasPreview );
        Assert.Empty( fixture.Controller.State.Scene.Shapes );
        fixture.Server.TabletFrame( tool, new( ) { Down = false } );
        fixture.Flush( );
        fixture.Server.TabletFrame( tool, new( ) { Position = (120, 190) } );
        fixture.Flush( );
        Assert.Single( fixture.Controller.State.Scene.Shapes );
        Assert.False( fixture.Controller.State.HasPreview );
        fixture.Server.TabletFrame( tool, new( ) { Position = (100, 180), Down = true } );
        fixture.Flush( );
        fixture.Server.TabletFrame( tool, new( ) { Position = (200, 200), Down = false, Near = false } );
        fixture.Flush( );
        Assert.Equal( 2, fixture.Controller.State.Scene.Shapes.Length );
        var pen = Assert.IsType<StrokeShape>( fixture.Controller.State.Scene.Shapes[0] );

        Assert.Equal( new Point2( 500, 180 ), pen.Placement.Origin );
        fixture.Clock.Advance( TimeSpan.FromSeconds( 1 ) );
        fixture.Server.TouchDown( 2, 100, 180, outputName: "B" );
        fixture.Server.TouchMotion( 2, 200, 200 );
        fixture.Server.TouchUp( 2 );
        fixture.Flush( );
        Assert.Equal( 2, fixture.Controller.State.Scene.Shapes.Length );
        fixture.Server.TouchUp( 1 );
        fixture.Flush( );
        fixture.Server.TouchDown( 3, 100, 180, outputName: "B" );
        fixture.Server.TouchMotion( 3, 200, 200 );
        fixture.Server.TouchUp( 3 );
        fixture.Flush( );
        Assert.Equal( 3, fixture.Controller.State.Scene.Shapes.Length );
        Assert.Null( fixture.Server.Failure );
    }

    [Fact]
    public void IdleHoverStillMovesTheToolbarToAnotherMonitor( )
    {
        using var fixture = TwoMonitors( FingerDrawingMode.Always );
        fixture.Server.AddTabletTree( );
        fixture.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( fixture.Server.TabletTree );
        fixture.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B" } );
        fixture.Flush( );

        Assert.Equal( "B", fixture.Controller.State.ActiveOutputName );
        Assert.Empty( fixture.Controller.State.Scene.Shapes );
        Assert.Null( fixture.Server.Failure );
    }

    [Fact]
    public void HoverAndTipOnAnotherMonitorCannotTakeAHeldMouseContact( )
    {
        using var fixture = TwoMonitors( FingerDrawingMode.Always );
        fixture.Server.EnterPointer( 100, 180, outputName: "A" );
        fixture.Server.LeftButton( true );
        fixture.Flush( );
        Assert.True( fixture.Controller.State.HasPreview );
        fixture.Server.AddTabletTree( );
        fixture.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( fixture.Server.TabletTree );
        fixture.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B" } );
        fixture.Flush( );
        Assert.Equal( "A", fixture.Controller.State.ActiveOutputName );
        Assert.True( fixture.Controller.State.HasPreview );
        fixture.Server.TabletFrame( tool, new( ) { Down = true } );
        fixture.Flush( );
        Assert.Equal( "A", fixture.Controller.State.ActiveOutputName );
        Assert.True( fixture.Controller.State.HasPreview );
        fixture.Server.TabletFrame( tool, new( ) { Down = false, Near = false } );
        fixture.Server.MovePointer( 200, 200 );
        fixture.Server.LeftButton( false );
        fixture.Flush( );

        Assert.Single( fixture.Controller.State.Scene.Shapes );
        Assert.Null( fixture.Server.Failure );
    }

    [Fact]
    public void APenQuarantinesIgnoredFingersAfterIdleHoverMovesTheToolbar( )
    {
        using var fixture = TwoMonitors( FingerDrawingMode.Always );
        fixture.Server.SeatCapabilities( AllCapabilities );
        fixture.Flush( );
        fixture.Flush( );
        fixture.Server.TouchDown( 1, 100, 180, outputName: "A" );
        fixture.Server.TouchDown( 2, 150, 180, outputName: "A" );
        fixture.Server.TouchMotion( 1, 200, 200 );
        fixture.Server.TouchUp( 1 );
        fixture.Flush( );
        Assert.Single( fixture.Controller.State.Scene.Shapes );
        fixture.Server.AddTabletTree( );
        fixture.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( fixture.Server.TabletTree );
        fixture.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B" } );
        fixture.Flush( );
        Assert.Equal( "B", fixture.Controller.State.ActiveOutputName );
        fixture.Server.TabletFrame( tool, new( ) { Down = true } );
        fixture.Flush( );
        fixture.Server.TabletFrame( tool, new( ) { Position = (200, 200), Down = false } );
        fixture.Flush( );
        Assert.Equal( 2, fixture.Controller.State.Scene.Shapes.Length );
        fixture.Server.TouchDown( 3, 100, 180, outputName: "B" );
        fixture.Server.TouchMotion( 3, 200, 200 );
        fixture.Server.TouchUp( 3 );
        fixture.Flush( );
        Assert.Equal( 2, fixture.Controller.State.Scene.Shapes.Length );
        fixture.Server.TouchUp( 2 );
        fixture.Flush( );
        fixture.Server.TouchDown( 4, 100, 180, outputName: "B" );
        fixture.Server.TouchMotion( 4, 200, 200 );
        fixture.Server.TouchUp( 4 );
        fixture.Flush( );
        Assert.Equal( 3, fixture.Controller.State.Scene.Shapes.Length );
        Assert.Null( fixture.Server.Failure );
    }

    [Fact]
    public void ACompletedRefusedTipCannotCancelALaterFingerSelection( )
    {
        using var fixture = TwoMonitors( FingerDrawingMode.Always, pinned: true );
        EnableTouch( fixture );
        fixture.Server.TouchDown( 1, 120, 180, outputName: "A" );
        fixture.Server.TouchMotion( 1, 200, 200 );
        fixture.Server.TouchUp( 1 );
        fixture.Flush( );
        var shape = Assert.Single( fixture.Controller.State.Scene.Shapes );
        fixture.Controller.Execute( SelectCommand );
        fixture.Server.AddTabletTree( );
        fixture.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( fixture.Server.TabletTree );
        fixture.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B", Down = true } );
        fixture.Flush( );
        fixture.Server.TabletFrame( tool, new( ) { Down = false } );
        fixture.Flush( );
        fixture.Server.TouchDown( 2, 80, 150, outputName: "A" );
        fixture.Server.TouchMotion( 2, 220, 210 );
        fixture.Flush( );
        var captured = fixture.Controller.Router.Captured;

        Assert.NotNull( captured );
        fixture.Server.TabletFrame( tool, new( ) { Position = (150, 190) } );
        fixture.Flush( );
        Assert.Equal( captured, fixture.Controller.Router.Captured );
        fixture.Server.TouchMotion( 2, 240, 220 );
        fixture.Server.TouchUp( 2 );
        fixture.Flush( );
        Assert.Equal( [shape.Id], fixture.Controller.State.Selection );
        Assert.Equal( "A", fixture.Controller.State.ActiveOutputName );
    }

    [Fact]
    public void RefusedTipThenToolChangeAndMotionCannotDrawUntilANewPress( )
    {
        using var fixture = TwoMonitors( FingerDrawingMode.Always, pinned: true );
        fixture.Controller.Execute( SelectCommand );
        fixture.Server.AddTabletTree( );
        fixture.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( fixture.Server.TabletTree );
        fixture.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B", Down = true } );
        fixture.Flush( );
        Assert.Null( fixture.Controller.Router.Captured );
        fixture.Controller.Execute( PenCommand );
        fixture.Server.TabletFrame( tool, new( ) { Position = (140, 190), Pressure = 32768 } );
        fixture.Flush( );
        Assert.Null( fixture.Controller.Router.Captured );
        Assert.False( fixture.Controller.State.HasPreview );
        Assert.Empty( fixture.Controller.State.Scene.Shapes );
        fixture.Server.TabletFrame( tool, new( ) { Down = false } );
        fixture.Flush( );
        fixture.Server.TabletFrame( tool, new( ) { Position = (180, 180), Down = true } );
        fixture.Flush( );
        fixture.Server.TabletFrame( tool, new( ) { Position = (240, 200), Down = false } );
        fixture.Flush( );
        var shape = Assert.IsType<StrokeShape>( Assert.Single( fixture.Controller.State.Scene.Shapes ) );

        Assert.Equal( new Point2( 580, 180 ), shape.Placement.Origin );
        Assert.Null( fixture.Controller.Router.Captured );
        Assert.Equal( "A", fixture.Controller.State.ActiveOutputName );
        Assert.Null( fixture.Server.Failure );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TheFirstOfTwoLandingPensKeepsTheSeatRegardlessOfArrivalOrder( bool reverse )
    {
        using var fixture = TwoMonitors( FingerDrawingMode.Always );
        fixture.Server.AddTabletTree( );
        fixture.Flush( );
        var first = Assert.IsType<FakeTabletTree>( fixture.Server.TabletTree );
        fixture.Server.AddTabletTree( );
        fixture.Flush( );
        var second = Assert.IsType<FakeTabletTree>( fixture.Server.TabletTree );
        fixture.Server.TabletFrame( reverse ? second : first, new( ) { Near = true, Position = (100, 180), OutputName = "B", Down = true } );
        fixture.Server.TabletFrame( reverse ? first : second, new( ) { Near = true, Position = (200, 180), OutputName = "B", Down = true } );
        fixture.Flush( );

        Assert.Equal( "B", fixture.Controller.State.ActiveOutputName );
        Assert.NotNull( fixture.Controller.Router.Captured );
        Assert.True( fixture.Controller.State.HasPreview );
        Assert.Empty( fixture.Controller.State.Scene.Shapes );
        fixture.Server.TabletFrame( first, new( ) { Down = false } );
        fixture.Server.TabletFrame( second, new( ) { Down = false } );
        fixture.Flush( );
        Assert.Single( fixture.Controller.State.Scene.Shapes );
        fixture.Server.TabletFrame( second, new( ) { Position = (100, 180), Down = true } );
        fixture.Flush( );
        fixture.Server.TabletFrame( second, new( ) { Position = (200, 200), Down = false } );
        fixture.Flush( );
        Assert.Equal( 2, fixture.Controller.State.Scene.Shapes.Length );
        fixture.Server.TabletFrame( first, new( ) { Position = (150, 180), Down = true } );
        fixture.Flush( );
        fixture.Server.TabletFrame( first, new( ) { Position = (250, 200), Down = false } );
        fixture.Flush( );
        Assert.Equal( 3, fixture.Controller.State.Scene.Shapes.Length );
        Assert.Null( fixture.Controller.Router.Captured );
        Assert.Null( fixture.Server.Failure );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void SuppressedHoverFollowsAfterTheContactLiftsWithoutANewPenEntry( bool mouse )
    {
        using var fixture = TwoMonitors( FingerDrawingMode.Always );
        StartContact( fixture, mouse );
        fixture.Server.AddTabletTree( );
        fixture.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( fixture.Server.TabletTree );
        fixture.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B" } );
        fixture.Flush( );
        Assert.Equal( "A", fixture.Controller.State.ActiveOutputName );
        EndContact( fixture, mouse );
        fixture.Flush( );

        Assert.Equal( "B", fixture.Controller.State.ActiveOutputName );
        Assert.Single( fixture.Controller.State.Scene.Shapes );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void SuppressedHoverIsDiscardedIfTheToolLeavesOrIsRemoved( bool removed )
    {
        using var fixture = TwoMonitors( FingerDrawingMode.Always );
        StartContact( fixture, mouse: false );
        fixture.Server.AddTabletTree( );
        fixture.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( fixture.Server.TabletTree );
        fixture.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B" } );
        fixture.Flush( );
        if ( removed )
        {
            fixture.Server.RemoveTabletTree( tool );
        }
        else
        {
            fixture.Server.TabletFrame( tool, new( ) { Near = false } );
        }

        fixture.Flush( );
        EndContact( fixture, mouse: false );
        fixture.Flush( );
        Assert.Equal( "A", fixture.Controller.State.ActiveOutputName );
        Assert.Single( fixture.Controller.State.Scene.Shapes );
    }

    private static void EnableTouch( RuntimeFixture fixture )
    {
        fixture.Server.SeatCapabilities( AllCapabilities );
        fixture.Flush( );
        fixture.Flush( );
    }

    private static void StartContact( RuntimeFixture fixture, bool mouse )
    {
        if ( mouse )
        {
            fixture.Server.EnterPointer( 100, 180, outputName: "A" );
            fixture.Server.LeftButton( true );
            fixture.Server.MovePointer( 200, 200 );
        }
        else
        {
            EnableTouch( fixture );
            fixture.Server.TouchDown( 1, 100, 180, outputName: "A" );
            fixture.Server.TouchMotion( 1, 200, 200 );
        }

        fixture.Flush( );
        Assert.True( fixture.Controller.State.HasPreview );
    }

    private static void EndContact( RuntimeFixture fixture, bool mouse )
    {
        if ( mouse )
        {
            fixture.Server.LeftButton( false );
        }
        else
        {
            fixture.Server.TouchUp( 1 );
        }
    }

    private static RuntimeFixture TwoMonitors( FingerDrawingMode mode, bool pinned = false ) => new( tablet: true, fingerDrawing: mode, outputs:
    [
        // Keep the canvas contacts clear of status and pan controls; the horizontal monitor positions stay fixed for the coordinate assertions.
        new( 120, "wl_output", 4, new( "A", 400, 400, 0, 0, 400, 400 ) ),
        new( 121, "wl_output", 4, new( "B", 400, 400, 400, 0, 400, 400 ) ),
        new( 122, "zxdg_output_manager_v1", 3 )
    ], outputName: "A", arrange: monitors => new( [.. monitors.Select( monitor => new MonitorTaking( monitor.Id, monitor.Name! ) )] )
    { ToolbarRole = pinned ? "A" : null } );
}
