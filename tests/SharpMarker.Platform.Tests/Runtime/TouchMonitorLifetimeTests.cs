using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class TouchMonitorLifetimeTests
{
    [Fact]
    public void NextMonitorKeepsBothOutputsAndDrainsSpentFingersBeforeDrawingOnTheNewMonitor( )
    {
        using var fixture = new RuntimeFixture( outputs:
        [
            new( 105, "wl_output", 4, new( "A", 400, 240, 0, 0, 400, 240 ) ),
            new( 106, "wl_output", 4, new( "B", 480, 300, 400, 0, 480, 300 ) ),
            new( 107, "zxdg_output_manager_v1", 3 )
        ], outputName: "A", arrange: monitors => new( [.. monitors.Select( monitor => new MonitorTaking( monitor.Id, monitor.Name! ) )] ),
            touch: new( true ) );

        var app = fixture.Controller;
        app.ApplyConfiguration( app.State.Config with { Toolbar = new( ) { Visible = false } } );
        fixture.Server.SeatCapabilities( 7 );
        fixture.Flush( );
        fixture.Flush( );
        fixture.Server.EnterKeyboard( "A" );
        fixture.Flush( );
        fixture.Server.TouchDown( 1, 100, 120, "A", frame: false );
        fixture.Server.TouchDown( 2, 200, 120, "A", frame: false );
        fixture.Server.TouchFrame( );
        fixture.Server.TouchMotion( 1, 120, 120, frame: false );
        fixture.Server.TouchMotion( 2, 220, 120, frame: false );
        fixture.Server.TouchFrame( );
        fixture.Flush( );
        Assert.True( app.IsViewGestureActive );
        Assert.Equal( 1, app.State.Viewport.Zoom );
        Assert.Equal( new Vector2( -20, 0 ), app.State.Viewport.Offset );

        // Ctrl+Alt+Shift+Right takes the real command and runtime monitor handoff paths, keeping A connected.
        fixture.Server.Chord( 106, 29, 56, 42 );
        fixture.Flush( );
        Assert.Equal( 2, fixture.Runtime.MonitorCount );
        Assert.Equal( 2, app.State.OutputCount );
        Assert.Equal( "B", fixture.Runtime.CaptureGeometry.Name );
        Assert.Equal( new Size2( 480, 300 ), app.State.Viewport.Size );
        Assert.False( app.IsViewGestureActive );
        Assert.Equal( new Vector2( -20, 0 ), app.State.Viewport.Offset );
        var view = app.State.Viewport;
        fixture.Server.TouchDown( 3, 100, 120, "B" );
        fixture.Server.TouchMotion( 3, 150, 150 );
        fixture.Flush( );
        Assert.False( app.State.HasPreview );
        Assert.Empty( app.State.Scene.Shapes );
        Assert.Equal( view, app.State.Viewport );

        // Even the new finger stays spent after the original pair lifts, until the entire physical sequence drains.
        fixture.Server.TouchUp( 1 );
        fixture.Server.TouchUp( 2 );
        fixture.Server.TouchMotion( 3, 180, 160 );
        fixture.Server.TouchUp( 3 );
        fixture.Flush( );
        Assert.False( app.State.HasPreview );
        Assert.Empty( app.State.Scene.Shapes );
        Assert.Equal( view, app.State.Viewport );
        fixture.Server.TouchDown( 3, 100, 120, "B" );
        fixture.Server.TouchMotion( 3, 150, 150 );
        fixture.Server.TouchUp( 3 );
        fixture.Flush( );
        Assert.Single( app.State.Scene.Shapes );
        Assert.Null( fixture.Server.Failure );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RuntimeOutputRemovalEndsTouchAndAdmitsTheNextStrokeOnTheRemainingMonitor( bool settled )
    {
        using var fixture = new RuntimeFixture( outputs:
        [
            new( 105, "wl_output", 4, new( "A", 400, 240, 0, 0, 400, 240 ) ),
            new( 106, "wl_output", 4, new( "B", 480, 300, 400, 0, 480, 300 ) ),
            new( 107, "zxdg_output_manager_v1", 3 )
        ], outputName: "A", arrange: monitors => new( [.. monitors.Select( monitor => new MonitorTaking( monitor.Id, monitor.Name! ) )] ),
            touch: new( true ) );

        var app = fixture.Controller;
        app.ApplyConfiguration( app.State.Config with { Toolbar = new( ) { Visible = false } } );
        fixture.Server.SeatCapabilities( 7 );
        fixture.Flush( );
        fixture.Flush( );
        Assert.Equal( 2, fixture.Runtime.MonitorCount );
        fixture.Server.TouchDown( 1, 100, 120, "A", frame: false );
        fixture.Server.TouchDown( 2, 200, 120, "A", frame: false );
        fixture.Server.TouchFrame( );
        fixture.Server.TouchMotion( 1, 120, 120, frame: false );
        fixture.Server.TouchMotion( 2, 220, 120, frame: false );
        fixture.Server.TouchFrame( );
        fixture.Flush( );
        Assert.True( app.IsViewGestureActive );
        Assert.Equal( new Vector2( -20, 0 ), app.State.Viewport.Offset );
        if ( settled )
        {
            fixture.Server.TouchUp( 1 );
            fixture.Flush( );
        }

        // Only the compositor changes topology; the real owner loop must resize and retarget the native seat itself.
        fixture.Server.RemoveGlobal( 105 );
        fixture.Flush( );
        Assert.Equal( 1, fixture.Runtime.MonitorCount );
        Assert.Equal( "B", fixture.Runtime.CaptureGeometry.Name );
        Assert.Equal( new Size2( 480, 300 ), app.State.Viewport.Size );
        Assert.False( app.IsViewGestureActive );
        Assert.Equal( new Vector2( -20, 0 ), app.State.Viewport.Offset );
        var view = app.State.Viewport;
        fixture.Server.TouchMotion( 2, 250, 120 );
        fixture.Server.TouchUp( 2 );
        if ( !settled )
        {
            fixture.Server.TouchUp( 1 );
        }

        fixture.Flush( );
        Assert.Equal( view, app.State.Viewport );
        Assert.Empty( app.State.Scene.Shapes );
        fixture.Server.TouchDown( 3, 100, 120, "B" );
        fixture.Server.TouchMotion( 3, 150, 150 );
        fixture.Server.TouchUp( 3 );
        fixture.Flush( );
        Assert.Single( app.State.Scene.Shapes );
        Assert.False( app.IsViewGestureActive );
        Assert.Null( fixture.Server.Failure );
    }
}
