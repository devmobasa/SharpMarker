using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>A page per monitor: each monitor's own page by its role, the page the toolbar's monitor keeps, and the edges strokes stop at.</summary>
public sealed class MonitorPolicyPagesTests
{
    private readonly Scene _kept = Scene.Create( "Kept" );

    [Fact]
    public void AnotherMonitorShowsThePageKeptUnderItsRoleUnlessItIsTheActivePage( )
    {
        var f = PagePerMonitor( );
        var active = f.S.Scene.Id;

        f.S.App.BindView( "B", _kept.Id );

        Assert.Equal( _kept.Id, f.Policy.OwnPageOf( f.B ) );
        Assert.Null( f.Policy.OwnPageOf( f.C ) );

        f.S.App.BindView( "B", active );

        Assert.Null( f.Policy.OwnPageOf( f.B ) );
    }

    [Fact]
    public void NoMonitorShowsAPageOfItsOwnWithoutPagesPerMonitorASharedCanvasOrARole( )
    {
        var f = PagePerMonitor( );
        f.S.App.BindView( "B", _kept.Id );

        f.PagePerMonitor = false;
        Assert.Null( f.Policy.OwnPageOf( f.B ) );

        f.PagePerMonitor = true;
        var unshared = new MonitorPolicy<StandInHost>( f.S.App, f.Clock, f, ( ) => true );
        unshared.Open( f.A );
        unshared.Join( f.B );
        unshared.TakeArrangement( new( [new( 1, "A" ), new( 2, "B" )] ) );
        Assert.Null( unshared.OwnPageOf( f.B ) );

        f.B.OutputId = 9;
        Assert.Null( f.Policy.OwnPageOf( f.B ) );

        f.B.OutputId = null;
        Assert.Null( f.Policy.OwnPageOf( f.B ) );
    }

    [Fact]
    public void TheToolbarsMonitorKeepsTheActivePageUnderItsRole( )
    {
        var f = PagePerMonitor( );
        var active = f.S.Scene.Id;

        f.Policy.KeepActivePage( );
        Assert.Equal( active, f.S.Session.ViewPages["A"] );

        f.Policy.MoveToolbarTo( f.B );
        f.Policy.KeepActivePage( );

        Assert.Equal( active, f.S.Session.ViewPages["B"] );
        Assert.Empty( f.Performed );
    }

    [Fact]
    public void WithoutPagesPerMonitorNoPageIsKept( )
    {
        var f = PagePerMonitor( );
        f.PagePerMonitor = false;

        f.Policy.KeepActivePage( );

        Assert.Empty( f.S.Session.ViewPages );
    }

    /// <summary>
    /// A session loaded during the showing keeps another page for the toolbar's monitor than the one last kept there: that page is shown
    /// first, rather than overwritten by the page that was active.
    /// </summary>
    [Fact]
    public void ASessionLoadedSinceShowsThePageTheToolbarsMonitorKeepsInItFirst( )
    {
        var f = PagePerMonitor( );
        f.Policy.KeepActivePage( );

        f.S.App.BindView( "A", _kept.Id );
        f.Policy.KeepActivePage( );

        Assert.Single( f.Performed );
        Assert.Equal( _kept.Id, f.S.Scene.Id );
        Assert.Equal( _kept.Id, f.S.Session.ViewPages["A"] );
    }

    [Fact]
    public void TheToolbarArrivingAtAMonitorWithAPageOfItsOwnMakesThatPageTheActiveOne( )
    {
        var f = PagePerMonitor( );
        f.S.App.BindView( "B", _kept.Id );

        f.Policy.ShowOwnPage( f.C );
        Assert.Empty( f.Performed );

        f.Policy.ShowOwnPage( f.B );

        Assert.Single( f.Performed );
        Assert.Equal( _kept.Id, f.S.Scene.Id );
    }

    [Fact]
    public void AnotherMonitorIsOpaqueWhereItsOwnPagesBoardCoversItOrElseWhereTheActivePagesDoes( )
    {
        var board = Scene.Create( "Board", board: BoardId.Whiteboard );
        var f = new MonitorPolicyFixture( MonitorPolicyFixture.WithPages( board ) ) { PagePerMonitor = true };

        f.S.App.BindView( "B", board.Id );

        Assert.True( f.Policy.IsOpaque( f.B ) );
        Assert.Equal( f.S.App.IsOpaque, f.Policy.IsOpaque( f.C ) );
        Assert.False( f.Policy.IsOpaque( f.C ) );
    }

    /// <summary>
    /// A stroke held onto a monitor that shows another page ends just before its edge, a sixty-fourth of a pixel away, however fast the
    /// move was; a move that never reaches such a monitor goes on.
    /// </summary>
    [Fact]
    public void AStrokeHeldOntoAMonitorShowingAnotherPageEndsJustBeforeItsEdge( )
    {
        var f = PagePerMonitor( );
        f.S.App.BindView( "B", _kept.Id );
        var edge = new Point2( 400 - 1 / 64f, 100 );

        Assert.Equal( edge, f.Policy.PageEdgeOn( new( 300, 100 ), new( 500, 100 ) ) );
        Assert.Equal( edge, f.Policy.PageEdgeOn( new( 300, 100 ), new( 1100, 100 ) ) );
        Assert.Null( f.Policy.PageEdgeOn( new( 100, 100 ), new( 380, 100 ) ) );

        f.PagePerMonitor = false;
        Assert.Null( f.Policy.PageEdgeOn( new( 300, 100 ), new( 500, 100 ) ) );
    }

    [Fact]
    public void APressOnAnotherMonitorActsAtOnceOnlyWhereItShowsTheActivePageAndTheControllerLetsIt( )
    {
        var f = PagePerMonitor( );
        f.S.App.BindView( "B", _kept.Id );

        Assert.False( f.Policy.MayPressOn( f.B, MouseButton.Left, toolbarStays: false ) );
        Assert.True( f.Policy.MayPressOn( f.C, MouseButton.Left, toolbarStays: false ) );
        Assert.False( f.Policy.MayPressOn( f.C, MouseButton.Right, toolbarStays: false ) );
        Assert.False( f.Policy.MayPressOn( null, MouseButton.Left, toolbarStays: false ) );
    }

    private MonitorPolicyFixture PagePerMonitor( ) => new( MonitorPolicyFixture.WithPages( _kept ) ) { PagePerMonitor = true };
}
