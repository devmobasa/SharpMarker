using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The quiet status line of a monitor without the toolbar names the monitor, the board and page it shows and passthrough, in the status
/// bar's corner, so two monitors on different pages of one board no longer look alike.
/// </summary>
public sealed class QuietStatusLineTests
{
    private static readonly Size2 Monitor = new( 960, 540 );

    private static string Line( DisplayNode? node ) => Assert.IsType<StatusVisual>( node?.Payload ).Text;

    [Fact]
    public void AMonitorShowingTheActivePageNamesItselfAndItsBoardInTheStatusBarsCorner( )
    {
        var s = Scenario.Start( );

        var node = s.App.QuietStatus( "DP-2", null, passesThrough: false, Monitor );

        Assert.Equal( "DP-2 · " + s.Session.Document.ActiveBoard.Name, Line( node ) );
        Assert.Equal( 8, node!.Bounds.Left );
        Assert.Equal( Monitor.Height - 8, node.Bounds.Bottom );
        Assert.True( node.Opacity < 1 );
    }

    [Fact]
    public void AMonitorKeepingAnotherPageOfTheBoardSaysWhichAndThatItPassesInputThrough( )
    {
        var initial = Session.Create( );
        var second = Scene.Create( "Page 2" );
        var session = initial with
        {
            Document = initial.Document with { Scenes = initial.Document.Scenes.Add( second ) },
            Histories = initial.Histories.SetItem( second.Id, SceneHistory.Empty )
        };

        var s = Scenario.Start( session: session );

        var line = Line( s.App.QuietStatus( "DP-1", second.Id, passesThrough: true, Monitor ) );

        Assert.Contains( UiText.English.Status.PagePosition( 2, 2 ), line, StringComparison.Ordinal );
        Assert.EndsWith( " · " + UiText.English.ChromeNotices.Passthrough, line, StringComparison.Ordinal );
    }

    [Fact]
    public void NoLineShowsWhileTheStatusBarIsHidden( )
    {
        var config = new AppConfig( );
        var s = Scenario.Start( config: config with { Overlay = config.Overlay with { ShowStatusBar = false } } );

        Assert.Null( s.App.QuietStatus( "DP-2", null, passesThrough: false, Monitor ) );
    }
}
