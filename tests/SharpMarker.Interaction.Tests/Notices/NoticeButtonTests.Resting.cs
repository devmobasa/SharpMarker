using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Where the toast rests, on outputs narrow, medium, wide and short: never on another surface, so all of each shows and takes its presses.</summary>
public sealed partial class NoticeButtonTests
{
    /// <summary>The surfaces a resting toast must keep clear of, by the owners of their nodes.</summary>
    private static readonly string[] RestingObstacles = ["recoveries:dismiss", "capture", "status", "toolbar", "board-badge", "input-hud"];

    public static TheoryData<int, int, bool, bool> Outputs( )
    {
        var data = new TheoryData<int, int, bool, bool>( );
        foreach ( var (width, height) in new[]
                 {
                     (480, 640), (640, 480), (800, 600), (960, 600), (1024, 768), (1366, 768), (1920, 1080), (2560, 1440), (800, 320),
                     (1280, 400), (1920, 360)
                 } )
        {
            foreach ( var delivering in new[] { false, true } )
            {
                data.Add( width, height, delivering, false );
                data.Add( width, height, delivering, true );
            }
        }

        return data;
    }

    /// <summary>
    /// With the recovery notice showing, a delivery chip or not, and the toolbar at the top or dragged to the bottom-right corner, the
    /// resting toast overlaps none of them, nor the status line, the badge or the input HUD. On a narrow output it stands above the recovery
    /// notice, as it stands above a delivery chip or a toolbar below it.
    /// </summary>
    [Theory]
    [MemberData( nameof( Outputs ) )]
    public void TheRestingToastOverlapsNoOtherSurface( int width, int height, bool delivering, bool toolbarBelow )
    {
        var config = new AppConfig
        {
            InputHud = new( ) { Enabled = true, ShowMouse = true },
            Toolbar = toolbarBelow ? new( ) { PositionX = 1, PositionY = 1 } : new( )
        };

        var s = Scenario
            .Start( config, size: new( width, height ) )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.DeleteScene );

        s.App.ShowRecoveryNotice( 2 );
        if ( delivering )
        {
            s = Delivering( s );
        }

        var toast = Node( s, "page-deleted" );
        var overlapped = s
            .App.Build( )
            .Where( node => RestingObstacles.Any( owner => node.Key.Owner.StartsWith( owner, StringComparison.Ordinal ) ) )
            .Where( node => toast.Intersect( node.Bounds ) is { IsEmpty: false } )
            .Select( node => node.Key.Owner )
            .Distinct( );

        Assert.Empty( overlapped );
        Assert.True( toast.Top >= 0 );
        Assert.Contains( "recoveries", s.Surfaces );
        Assert.Equal( delivering, s.Surfaces.Contains( "capture" ) );
    }

    /// <summary>On a wide output the recovery notice is far to the left, and the toast keeps its place at the bottom of the band.</summary>
    [Fact]
    public void AWideOutputKeepsTheToastInTheBand( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.DeleteScene );

        s.App.ShowRecoveryNotice( 2 );

        Assert.Equal( 1072f, Node( s, "page-deleted" ).Bottom );
    }
}
