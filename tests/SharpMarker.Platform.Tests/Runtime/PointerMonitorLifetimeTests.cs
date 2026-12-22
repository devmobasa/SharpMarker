using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// A monitor that goes away takes the mouse press held on it along, as no leave or release comes for a surface that is gone. The next
/// stroke then lies where it is drawn.
/// </summary>
[Collection( "Native environment" )]
public sealed class PointerMonitorLifetimeTests
{
    private const uint FirstOutput = 105;

    private const uint SecondOutput = 106;

    private const string First = "A";

    private const string Second = "B";

    /// <summary>While the mouse holds a press, no finger can draw, so a press that outlived its monitor blocked them all.</summary>
    /// <param name="closing">The output that goes away while the button is held on it.</param>
    /// <param name="on">The monitor of the held press.</param>
    /// <param name="left">The monitor that stays.</param>
    [Theory]
    [InlineData( FirstOutput, First, Second )]
    [InlineData( SecondOutput, Second, First )]
    public void AFingerDrawsOnTheMonitorThatStays( uint closing, string on, string left )
    {
        using var fixture = Start( );
        var app = fixture.Controller;
        HoldAStroke( fixture, on );
        Close( fixture, closing );
        var before = app.State.Scene.Shapes.Length;

        fixture.Server.TouchDown( 1, 100, 120, left );
        fixture.Server.TouchMotion( 1, 150, 150 );
        fixture.Server.TouchUp( 1 );
        fixture.Flush( );

        Assert.Equal( before + 1, app.State.Scene.Shapes.Length );
        Assert.Null( fixture.Server.Failure );
    }

    /// <summary>The held press kept its monitor's place on the canvas, which then moved the next stroke by as much.</summary>
    [Fact]
    public void TheNextMouseStrokeStaysUnderThePointer( )
    {
        using var fixture = Start( );
        var app = fixture.Controller;
        HoldAStroke( fixture, Second );
        Close( fixture, SecondOutput );
        var before = app.State.Scene.Shapes.Length;

        fixture.Server.EnterPointer( 100, 120, First );
        fixture.Server.LeftButton( pressed: true );
        fixture.Server.MovePointer( 150, 150 );
        fixture.Server.LeftButton( pressed: false );
        fixture.Flush( );

        Assert.Equal( before + 1, app.State.Scene.Shapes.Length );
        var stroke = Assert.IsType<StrokeShape>( app.State.Scene.Shapes[^1] );
        Assert.Equal( new Point2( 100, 120 ), stroke.Placement.Origin );
        Assert.Equal( new Vector2( 50, 30 ), stroke.Points[^1] - stroke.Points[0] );
        Assert.Null( fixture.Server.Failure );
    }

    /// <summary>The press comes with the enter, before the toolbar can follow the pointer to that monitor.</summary>
    private static void HoldAStroke( RuntimeFixture fixture, string monitor )
    {
        fixture.Server.EnterPointer( 200, 100, monitor );
        fixture.Server.LeftButton( pressed: true );
        fixture.Server.MovePointer( 240, 140 );
        fixture.Flush( );
        Assert.True( fixture.Controller.State.HasPreview );
    }

    private static void Close( RuntimeFixture fixture, uint output )
    {
        fixture.Server.RemoveGlobal( output );
        fixture.Flush( );
        Assert.Equal( 1, fixture.Runtime.MonitorCount );
        Assert.False( fixture.Controller.State.HasPreview );
    }

    private static RuntimeFixture Start( )
    {
        var fixture = new RuntimeFixture( outputs:
        [
            new( FirstOutput, "wl_output", 4, new( First, 400, 240, 0, 0, 400, 240 ) ),
            new( SecondOutput, "wl_output", 4, new( Second, 480, 300, 400, 0, 480, 300 ) ),
            new( 107, "zxdg_output_manager_v1", 3 )
        ], outputName: First, arrange: monitors => new( [.. monitors.Select( monitor => new MonitorTaking( monitor.Id, monitor.Name! ) )] ),
            touch: new( true ) );

        var app = fixture.Controller;
        app.ApplyConfiguration( app.State.Config with { Toolbar = new( ) { Visible = false } } );
        fixture.Server.SeatCapabilities( 7 );
        fixture.Flush( );
        fixture.Flush( );
        Assert.Equal( 2, fixture.Runtime.MonitorCount );

        return fixture;
    }
}
