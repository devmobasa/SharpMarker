using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>A freeze of every monitor follows the toolbar between them: the monitor it arrives at shows its own tile as the frozen desktop.</summary>
public sealed class SeveralMonitorsFreezeMoveTests
{
    private static readonly FrozenTile First = new( "DP-1", new( new string( 'a', 64 ) ), true, new( 0, 0, 960, 540 ) );

    private static readonly FrozenTile Second = new( "DP-2", new( new string( 'b', 64 ) ), true, new( 960, 0, 1920, 540 ) );

    private static readonly MonitorPlace AtFirst = new( First.Output, First.Area );

    private static readonly MonitorPlace AtSecond = new( Second.Output, Second.Area );

    /// <summary>Freeze screen on DP-1, completed with a tile for both monitors, DP-1's under the background's own asset.</summary>
    private static Scenario FrozenEverywhere( Session? session = null )
    {
        var s = Scenario.Start( session: session, size: new( 960, 540 ) );
        s.App.DirectCapture = true;
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );
        s.Command( CommandNames.ToggleFreeze );

        var background = new FrozenBackground( First.Asset, true ) { Tiles = [First, Second] };
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, background, new byte[] { 1 } ) );

        return s;
    }

    [Fact]
    public void TheFreezeFollowsTheToolbarToAnotherMonitorAndBack( )
    {
        var s = FrozenEverywhere( );

        var moved = s.App.ResizeViewport( new( 960, 540 ), new( 960, 0 ), AtSecond );

        Assert.Equal( Second.Asset, s.App.State.Viewport.Frozen?.Asset );
        Assert.Equal( [First, Second], s.App.State.Viewport.Frozen?.Tiles );
        Assert.True( s.App.IsZoomedOrFrozen );
        Assert.Contains( new SwitchFrozenDesktop( Second.Asset ), moved.Effects );
        Assert.Empty( moved.Effects.OfType<ClearFrozenAsset>( ) );

        var back = s.App.ResizeViewport( new( 960, 540 ), new( 0, 0 ), AtFirst );

        Assert.Equal( First.Asset, s.App.State.Viewport.Frozen?.Asset );
        Assert.Contains( new SwitchFrozenDesktop( First.Asset ), back.Effects );
    }

    [Fact]
    public void ALiveMonitorWithNoTileThatFitsItEndsTheFreeze( )
    {
        var s = FrozenEverywhere( );

        var moved = s.App.ResizeViewport( new( 1280, 720 ), new( 960, 0 ), new MonitorPlace( Second.Output, new( 960, 0, 2240, 720 ) ) );

        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.False( s.App.IsZoomedOrFrozen );
        Assert.Single( moved.Effects.OfType<ClearFrozenAsset>( ) );
    }

    [Fact]
    public void AResizeOfTheToolbarsMonitorEndsTheFreeze( )
    {
        var s = FrozenEverywhere( );

        s.App.ResizeViewport( new( 960, 540 ) );

        Assert.Null( s.App.State.Viewport.Frozen );
    }

    /// <summary>
    /// The toolbar arrives at a monitor that shows the whiteboard's page of its own: that monitor was frozen too, so it takes its own tile,
    /// and a region picked there is cropped from its own desktop, not the monitor left.
    /// </summary>
    [Fact]
    public void ArrivingAtAMonitorThatShowsABoardTakesItsOwnTile( )
    {
        var board = Scene.Create( "Board", board: BoardId.Whiteboard );
        var s = FrozenEverywhere( WithPages( board ) );

        s.App.ShowPage( board.Id );
        var moved = s.App.ResizeViewport( new( 960, 540 ), new( 960, 0 ), AtSecond );

        Assert.Equal( board.Id, s.Scene.Id );
        Assert.Equal( Second.Asset, s.App.State.Viewport.Frozen?.Asset );
        Assert.Contains( new SwitchFrozenDesktop( Second.Asset ), moved.Effects );
    }

    /// <summary>
    /// A freeze a blur made, not held by the user, survives the toolbar leaving the blurred page for another monitor's page: the monitor
    /// left still shows its tile under the blur.
    /// </summary>
    [Fact]
    public void AFreezeABlurNeedsSurvivesTheToolbarLeavingItsPage( )
    {
        var other = Scene.Create( "Other" );
        var initial = WithPages( other );
        var blurring = initial with { Tools = initial.Tools with { CurrentTool = Tool.Redaction, Redaction = new( RedactionMode.Blur ) } };
        var s = Scenario.Start( session: blurring, size: new( 960, 540 ) );
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );
        var blurred = s.Scene.Id;
        s.App.BindView( "DP-1", blurred );
        s.App.BindView( "DP-2", other.Id );

        s
            .Press( 200, 200 )
            .Move( 320, 280 )
            .Release( );

        var background = new FrozenBackground( First.Asset, true ) { Tiles = [First, Second] };
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, background, new byte[] { 1 } ) );
        Assert.Single( s.Scene.Shapes );

        s.App.ShowPage( other.Id );
        s.App.ResizeViewport( new( 960, 540 ), new( 960, 0 ), AtSecond );

        Assert.Equal( other.Id, s.Scene.Id );
        Assert.Equal( Second.Asset, s.App.State.Viewport.Frozen?.Asset );
    }

    private static Session WithPages( params Scene[] pages )
    {
        var initial = Session.Create( );

        return initial with
        {
            Document = initial.Document with { Scenes = initial.Document.Scenes.AddRange( pages ) },
            Histories = pages.Aggregate( initial.Histories, ( histories, page ) => histories.SetItem( page.Id, SceneHistory.Empty ) )
        };
    }

    [Fact]
    public void APageSwitchOnTheSameMonitorStillEndsTheFreeze( )
    {
        var initial = Session.Create( );
        var page = Scene.Create( "Second page" );
        var session = initial with
        {
            Document = initial.Document with { Scenes = initial.Document.Scenes.Add( page ) },
            Histories = initial.Histories.SetItem( page.Id, SceneHistory.Empty )
        };

        var s = FrozenEverywhere( session );

        s.Command( CommandNames.NextScene );

        Assert.Equal( page.Id, s.Scene.Id );
        Assert.Null( s.App.State.Viewport.Frozen );
    }
}
