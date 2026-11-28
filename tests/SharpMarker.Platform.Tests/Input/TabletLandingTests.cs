using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class TabletLandingTests
{
    private const string PenCommand = "tool.pen";

    [Fact]
    public void TheFirstTipMovesTheToolbarAndDrawsWithItsLandingPressure( )
    {
        using var f = Create( );
        f.Server.AddTabletTree( );
        f.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( f.Server.TabletTree );
        f.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B", Down = true, Pressure = 32768 } );
        f.Flush( );

        Assert.Equal( "B", f.Controller.State.ActiveOutputName );
        Assert.NotNull( f.Controller.Router.Captured );
        Assert.True( f.Controller.State.HasPreview );
        f.Server.TabletFrame( tool, new( ) { Position = (200, 200), Down = false } );
        f.Flush( );
        var stroke = Assert.IsType<StrokeShape>( Assert.Single( f.Controller.State.Scene.Shapes ) );

        Assert.Equal( new Point2( 500, 180 ), stroke.Placement.Origin );
        // Stored pressure is the rendered width factor, including the configured 25% minimum.
        Assert.InRange( stroke.Pressure!.Value[0], .6250f, .6251f );
        Assert.Null( f.Server.Failure );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ABlockedTipCannotDrawAfterItLiftsOrLeavesBeforePlacement( bool leaves )
    {
        using var f = Create( );
        f.Server.AddTabletTree( );
        f.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( f.Server.TabletTree );
        var capture = new OperationId( 901 );
        Assert.True( f.Runtime.SuppressForCapture( capture, _ => { } ) );
        f.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B", Down = true } );
        f.Flush( );
        Assert.Equal( "A", f.Controller.State.ActiveOutputName );
        Assert.False( f.Controller.State.HasPreview );
        f.Server.TabletFrame( tool, new( ) { Down = leaves ? null : false, Near = leaves ? false : null } );
        f.Flush( );
        f.Runtime.CompleteCapture( capture );
        f.Controller.Execute( PenCommand );
        f.Flush( );
        f.Server.TabletFrame( tool, new( ) { Position = (180, 190) } );
        f.Flush( );

        Assert.Empty( f.Controller.State.Scene.Shapes );
        Assert.False( f.Controller.State.HasPreview );
        Assert.Null( f.Controller.Router.Captured );
        Assert.Null( f.Server.Failure );
    }

    [Fact]
    public void DisconnectingTheLandingMonitorCancelsTheFirstStrokeWithoutResumingIt( )
    {
        using var f = Create( );
        f.Server.AddTabletTree( );
        f.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( f.Server.TabletTree );
        f.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B", Down = true } );
        f.Flush( );
        Assert.True( f.Controller.State.HasPreview );
        f.Server.RemoveGlobal( 121 );
        f.Flush( );
        f.Server.TabletFrame( tool, new( ) { Position = (180, 190), Down = false } );
        f.Flush( );

        Assert.Equal( "A", f.Controller.State.ActiveOutputName );
        Assert.Empty( f.Controller.State.Scene.Shapes );
        Assert.False( f.Controller.State.HasPreview );
        Assert.Null( f.Controller.Router.Captured );
        Assert.Null( f.Server.Failure );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AMonitorRemovedBeforeTheTipFrameCannotReceiveItsPress( bool hovering )
    {
        using var f = Create( pinned: hovering );
        f.Server.AddTabletTree( );
        f.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( f.Server.TabletTree );
        if ( hovering )
        {
            f.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B" } );
            f.Flush( );
        }

        // Removal and landing arrive in one protocol batch, before the owner loop retires the mirror host.
        f.Server.RemoveGlobal( 121 );
        f.Server.TabletFrame( tool, new( ) { Near = hovering ? null : true, Position = (120, 180), OutputName = "B", Down = true } );
        f.Flush( );

        Assert.Equal( "A", f.Controller.State.ActiveOutputName );
        Assert.False( f.Controller.State.HasPreview );
        Assert.Null( f.Controller.Router.Captured );
        f.Server.TabletFrame( tool, new( ) { Position = (200, 200), Down = false } );
        f.Flush( );
        Assert.Empty( f.Controller.State.Scene.Shapes );
        Assert.Null( f.Server.Failure );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TheEraserEndOrHeldBarrelErasesOnTheFirstToolbarMovingLanding( bool eraserEnd )
    {
        using var f = Create( );
        f.Server.AddTabletTree( );
        f.Flush( );
        var pen = Assert.IsType<FakeTabletTree>( f.Server.TabletTree );
        f.Server.TabletFrame( pen, new( ) { Near = true, Position = (100, 180), OutputName = "B", Down = true } );
        f.Flush( );
        f.Server.TabletFrame( pen, new( ) { Position = (200, 180), Down = false, Near = false } );
        f.Flush( );
        var ink = Assert.Single( f.Controller.State.Scene.Shapes );
        f.Runtime.FocusOutput( true );
        f.Flush( );
        Assert.Equal( "A", f.Controller.State.ActiveOutputName );
        f.Server.AddTabletTree( eraser: eraserEnd );
        f.Flush( );
        var eraser = Assert.IsType<FakeTabletTree>( f.Server.TabletTree );
        f.Server.TabletFrame( eraser, new( )
        {
            Near = true,
            Position = (150, 180),
            OutputName = "B",
            Down = true,
            Button = eraserEnd ? null : (0x14c, true)
        } );
        f.Flush( );
        Assert.Equal( "B", f.Controller.State.ActiveOutputName );
        Assert.Equal( Tool.Eraser, f.Controller.State.Session.Tools.CurrentTool );
        Assert.True( f.Controller.State.HasPreview );
        f.Server.TabletFrame( eraser, new( ) { Down = false, Near = false } );
        f.Flush( );

        Assert.DoesNotContain( f.Controller.State.Scene.Shapes, shape => shape.Id == ink.Id );
        Assert.Equal( Tool.Pen, f.Controller.State.Session.Tools.CurrentTool );
        Assert.Null( f.Server.Failure );
    }

    [Fact]
    public void ProximityOutCancelsAFirstLandingWithoutWaitingForTipUp( )
    {
        using var f = Create( );
        f.Server.AddTabletTree( );
        f.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( f.Server.TabletTree );
        f.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B", Down = true } );
        f.Flush( );
        Assert.True( f.Controller.State.HasPreview );
        f.Server.TabletFrame( tool, new( ) { Near = false } );
        f.Flush( );
        f.Server.TabletFrame( tool, new( ) { Position = (200, 200), Down = false } );
        f.Flush( );

        Assert.Empty( f.Controller.State.Scene.Shapes );
        Assert.False( f.Controller.State.HasPreview );
        Assert.Null( f.Controller.Router.Captured );
        Assert.Null( f.Server.Failure );
    }

    internal static RuntimeFixture Create( bool pinned = false ) => new( tablet: true, fingerDrawing: FingerDrawingMode.Always, outputs:
    [
        new( 120, "wl_output", 4, new( "A", 400, 400, 0, 0, 400, 400 ) ),
        new( 121, "wl_output", 4, new( "B", 400, 400, 400, 0, 400, 400 ) ),
        new( 122, "zxdg_output_manager_v1", 3 )
    ], outputName: "A", arrange: monitors => new( [.. monitors.Select( monitor => new MonitorTaking( monitor.Id, monitor.Name! ) )] )
    { ToolbarRole = pinned ? "A" : null } );
}
