using System.Runtime.CompilerServices;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Pages per monitor through the controller: views keep pages outside the history, and another monitor's page is drawn as it is.</summary>
public sealed class PagesPerMonitorTests
{
    [Fact]
    public void AViewKeepsItsPageOutsideTheHistoryAndAGonePageFallsBackToTheActiveOne( )
    {
        var s = Scenario.Start( );
        var first = s.App.ActivePage;
        s.Command( CommandNames.NewScene );
        var second = s.App.ActivePage;
        var undo = s.App.State.Session.Histories[second].Undo.Length;

        s.App.BindView( "DP-1", first );
        s.App.BindView( "HDMI-A-1", second );

        Assert.Equal( first, s.App.ViewPage( "DP-1" ) );
        Assert.Equal( second, s.App.ViewPage( "HDMI-A-1" ) );
        Assert.Null( s.App.ViewPage( "DP-2" ) );
        Assert.Equal( undo, s.App.State.Session.Histories[second].Undo.Length );

        s.App.BindView( "DP-2", new SceneId( Guid.NewGuid( ) ) );
        Assert.Null( s.App.ViewPage( "DP-2" ) );
    }

    [Fact]
    public void ShowingAViewsPageMakesItTheActivePage( )
    {
        var s = Scenario.Start( );
        var first = s.App.ActivePage;
        s.Command( CommandNames.NewScene );

        s.App.ShowPage( first );

        Assert.Equal( first, s.App.ActivePage );
    }

    [Fact]
    public void AnotherPageIsDrawnWithItsBoardOverTheWholeSurfaceAndItsShapes( )
    {
        var s = Scenario.Start( size: new( 800, 600 ) );
        var first = s.App.ActivePage;
        s
            .Press( 100, 100 )
            .Move( 200, 150 )
            .Release( );

        s.Command( CommandNames.NewScene );

        var nodes = s.App.PageNodes( first, new( 640, 540 ) );

        var background = Assert.Single( nodes, node => node.Key.Layer == NodeLayer.Background );
        Assert.Equal( new Rect2( 0, 0, 640, 540 ), background.Bounds );
        var document = Assert.IsType<DocumentVisual>( Assert.Single( nodes, node => node.Key.Layer == NodeLayer.Document ).Payload );
        Assert.Single( document.Nodes );
        Assert.Single( s.App.PageNodes( s.App.ActivePage, new( 640, 540 ) ) );
    }

    /// <summary>
    /// Two monitors that keep pages of their own are painted in turn every frame: each page keeps its nodes, so neither builds the other's
    /// again, and a frame of either allocates nothing. A change to one page builds nodes only for it, and keeps its unchanged shapes' nodes.
    /// </summary>
    [Fact]
    public void TwoMonitorsWithPagesOfTheirOwnKeepEachPagesNodes( )
    {
        var s = Scenario.Start( size: new( 800, 600 ) );
        var first = s.App.ActivePage;
        Draw( s, 100 );
        s.Command( CommandNames.NewScene );
        var second = s.App.ActivePage;
        Draw( s, 200 );
        s.Command( CommandNames.NewScene );
        s.App.BindView( "DP-1", first );
        s.App.BindView( "HDMI-A-1", second );

        var a = s.App.PageNodes( first, Mirror );
        var b = s.App.PageNodes( second, Mirror );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var frame = 0; frame < 100; frame++ )
        {
            Assert.True( a == s.App.PageNodes( first, Mirror ) );
            Assert.True( b == s.App.PageNodes( second, Mirror ) );
        }

        Assert.Equal( 0, GC.GetAllocatedBytesForCurrentThread( ) - before );

        s.App.ShowPage( first );
        Draw( s, 300 );
        s.App.ShowPage( second );
        var drawn = s.App.PageNodes( first, Mirror );
        var kept = Assert.IsType<DocumentVisual>( a[1].Payload ).Nodes;
        var shapes = Assert.IsType<DocumentVisual>( drawn[1].Payload ).Nodes;
        Assert.Equal( 2, shapes.Length );
        Assert.Same( kept[0], shapes[0] );
        Assert.True( b == s.App.PageNodes( second, Mirror ) );
    }

    /// <summary>Another session opened lets go of the pages the monitors showed of the one before, even though nothing asks for them again.</summary>
    [Fact]
    public void AnotherSessionLetsGoOfThePagesTheMonitorsShowed( )
    {
        var (scenario, page) = ShowPagesThenReplaceTheSession( );
        GC.Collect( );
        GC.WaitForPendingFinalizers( );
        GC.Collect( );
        Assert.False( page.IsAlive );
        GC.KeepAlive( scenario );
    }

    [MethodImpl( MethodImplOptions.NoInlining )]
    private static (Scenario Scenario, WeakReference Page) ShowPagesThenReplaceTheSession( )
    {
        var s = Scenario.Start( new AppConfig { Session = new( ) { Save = false } }, size: new( 800, 600 ) );
        var first = s.App.ActivePage;
        Draw( s, 100 );
        s.Command( CommandNames.NewScene );
        s.App.BindView( "DP-1", first );
        var shown = s.App.PageNodes( first, Mirror );
        var page = new WeakReference( Assert.IsType<DocumentVisual>( shown[1].Payload ).Nodes[0].Payload );
        var operation = s.App.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        Assert.True( operation.Accepted );
        s.Complete( operation.Id, OperationCompletion.Of( new SessionFileResolved( Session.Create( "Replacement" ), true, true, "Opened" ) ) );
        s.App.Build( );
        s.Effects.Clear( );

        return (s, page);
    }

    private static readonly Size2 Mirror = new( 640, 540 );

    private static void Draw( Scenario s, float y ) => s
        .Press( 100, y )
        .Move( 200, y + 50 )
        .Release( );
}
