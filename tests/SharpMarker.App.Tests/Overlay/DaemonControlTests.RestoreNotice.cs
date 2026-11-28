using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    /// <summary>
    /// An overlay launched on its own that restored drawings on the live desktop says so as it first shows, and offers Clear. A daemon
    /// restored its session long before it shows, so it stays quiet, as the overlays Wayscriber's daemon opens do.
    /// </summary>
    [Theory]
    [InlineData( new[] { "--active" }, true )]
    [InlineData( new[] { "--daemon" }, false )]
    public void ALaunchThatRestoredDrawingsSaysSoAsItFirstShows( string[] launch, bool announced )
    {
        var drawn = Scenario
            .Start( )
            .Press( 300, 300 )
            .Move( 360, 340 )
            .Release( );

        using var app = new Daemon( launch: launch, saved: drawn.Session );
        Assert.DoesNotContain( app.Controller.State.Surfaces.Items, surface => surface.Id.Value == "restored" );

        app.ShowThroughApplication( );
        app.PumpUntilShown( );

        Assert.Equal( announced, app.Controller.State.Surfaces.Items.Any( surface => surface.Id.Value == "recoveries" ) );
        Assert.Single( app.Controller.State.Scene.Shapes );
    }
}
