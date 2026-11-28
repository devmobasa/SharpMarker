using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>What another monitor paints of the frame the toolbar's monitor paints.</summary>
public sealed class MonitorPolicyNodesTests
{
    private static readonly Size2 MonitorSize = new( 400, 240 );

    private static readonly DisplayNode Board = new( new( NodeLayer.Background, "scene", 0 ), new( 0, 0, 960, 540 ), NodeSpace.Screen, "board" );

    private static readonly DisplayNode Drawing = new( new( NodeLayer.Document, "document", 0 ), new( 10, 10, 900, 200 ), NodeSpace.World, "drawing" );

    private static readonly DisplayNode Toolbar = new( new( NodeLayer.Chrome, "toolbar", 0 ), new( 10, 10, 300, 50 ), NodeSpace.Screen, "toolbar" );

    private static readonly DisplayNode Hover = new( new( NodeLayer.Live, "hover", 0 ), new( 400, 40, 420, 60 ), NodeSpace.Screen, "hover" );

    private static readonly DisplayNode Laser = new( new( NodeLayer.Presentation, "laser", 0 ), new( 440, 50, 460, 70 ), NodeSpace.Screen,
        new PresentationVisual( PresentationKind.Laser, new( 450, 60 ), 8, 1 ) );

    private static readonly DisplayNode Spotlight = new( new( NodeLayer.Presentation, "spotlight", 0 ), new( 0, 0, 400, 240 ), NodeSpace.Screen,
        new PresentationVisual( PresentationKind.Spotlight, new( 450, 60 ), 120, 0.6f ) { Magnification = 2 } );

    private static readonly DisplayNode Quiet = new( new( NodeLayer.Chrome, "quiet", 0 ), new( 300, 220, 400, 240 ), NodeSpace.Screen, "B" );

    [Fact]
    public void AnotherMonitorPaintsTheBoardOverItsWholeSurfaceTheCanvasAndItsQuietLineButNoChrome( )
    {
        var f = new MonitorPolicyFixture( );

        var shown = f.Policy.NodesElsewhere( f.B, [Board, Drawing, Toolbar, Hover], MonitorSize, Quiet );

        Assert.Equal( 3, shown.Length );
        Assert.Equal( Board with { Bounds = new( 0, 0, 400, 240 ) }, shown[0] );
        Assert.Same( Drawing, shown[1] );
        Assert.Same( Quiet, shown[2] );
    }

    [Fact]
    public void WithoutAQuietLineNothingFollowsTheCanvas( )
    {
        var f = new MonitorPolicyFixture( );

        var shown = f.Policy.NodesElsewhere( f.B, [Board, Drawing], MonitorSize, quiet: null );

        Assert.Equal( [Board with { Bounds = new( 0, 0, 400, 240 ) }, Drawing], shown );
    }

    [Fact]
    public void ThePointersPresentationIsMovedByTheMonitorsPlaceRelativeToTheToolbars( )
    {
        var f = new MonitorPolicyFixture( );

        var shown = f.Policy.NodesElsewhere( f.B, [Laser], MonitorSize, quiet: null );

        Assert.Equal( Laser with { Offset = new( -400, 0 ) }, Assert.Single( shown ) );
    }

    [Fact]
    public void TheSpotlightDimsTheWholeMonitorWithoutMagnifying( )
    {
        var f = new MonitorPolicyFixture( );

        var spotlight = Assert.Single( f.Policy.NodesElsewhere( f.B, [Spotlight], MonitorSize, quiet: null ) );

        var visual = Assert.IsType<PresentationVisual>( spotlight.Payload );
        Assert.Equal( new Vector2( -400, 0 ), spotlight.Offset );
        Assert.Equal( new Rect2( 400, 0, 800, 240 ), spotlight.Bounds );
        Assert.Equal( SpotlightValues.MinimumMagnification, visual.Magnification );
        Assert.Equal( new Point2( 450, 60 ), visual.Position );
    }

    [Fact]
    public void ThePlaceFollowsTheToolbarToAnotherMonitor( )
    {
        var f = new MonitorPolicyFixture( );

        f.Policy.MoveToolbarTo( f.B );
        var shown = f.Policy.NodesElsewhere( f.A, [Laser], MonitorSize, quiet: null );

        Assert.Equal( new Vector2( 400, 0 ), Assert.Single( shown ).Offset );
    }
}
