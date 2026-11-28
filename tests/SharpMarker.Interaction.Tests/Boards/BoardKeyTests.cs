using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Whiteboard's, Blackboard's and the live desktop's keys switch boards, and the page keys stay on the shown board.</summary>
public sealed class BoardKeyTests
{
    /// <summary>A board's key opens it; pressed on that board, it goes back to the board before, and to the live desktop at first.</summary>
    [Fact]
    public void ABoardsKeyOpensItAndPressedAgainGoesBackToTheBoardBefore( )
    {
        var s = Scenario.Start( );
        var desktop = s.Scene.Id;

        s.Key( TestKeys.CtrlW );
        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        var white = s.Scene.Id;
        s.Key( TestKeys.CtrlB );
        Assert.Equal( BoardId.Blackboard, s.Scene.Board );
        s.Key( TestKeys.CtrlB );
        Assert.Equal( white, s.Scene.Id );
        s.Key( TestKeys.CtrlW );
        Assert.Equal( BoardId.Blackboard, s.Scene.Board );
        s.Key( TestKeys.CtrlShiftT );
        Assert.Equal( desktop, s.Scene.Id );
        s
            .Key( TestKeys.CtrlW )
            .Key( TestKeys.CtrlW );

        Assert.Equal( desktop, s.Scene.Id );
        Assert.True( s.App.State.Backdrop.IsLive );
    }

    /// <summary>A session that is opened forgets the board before, so a board's key pressed on its board goes to the live desktop.</summary>
    [Fact]
    public void AnOpenedSessionForgetsTheBoardBefore( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureSessions( new( "Demonstration", FileOperationsAvailable: true ) );
        s
            .Key( TestKeys.CtrlB )
            .Key( TestKeys.CtrlW );

        var opened = BoardEdits.Switch( Session.Create( "Opened" ), BoardId.Whiteboard ).Value;

        s.Command( CommandNames.OpenSessionPanel );
        var open = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Open…" } ).Bounds.Center;

        s
            .Press( open.X, open.Y )
            .Release( );

        s.Complete( s
            .Effects.OfType<SessionFileRequest>( )
            .Last( ), new SessionFileResolved( opened, true, true, "Opened" ) );

        s.Key( TestKeys.CtrlW );

        Assert.Equal( BoardId.Overlay, s.Scene.Board );
    }

    /// <summary>
    /// The live desktop's key always lands on it: a page that kept a colour from before boards turns live, as an edit that can be undone, and
    /// keeps its drawings.
    /// </summary>
    [Fact]
    public void TheLiveDesktopsKeyClearsAColourKeptFromBeforeBoards( )
    {
        var drawn = Scenario
            .StartCanvas( )
            .Press( 100, 100 )
            .Move( 160, 140 )
            .Release( );

        var kinds = SharpMarker.Domain.Kinds.KindCatalog.Create( );
        var coloured = DocumentEdits.SetBackground( drawn.Session, drawn.Scene.Id, new BoardBackground( new( 30, 60, 90 ) ), kinds ).Value;

        var s = Scenario.Start( session: coloured );
        Assert.False( s.App.State.Backdrop.IsLive );

        s.Key( TestKeys.CtrlShiftT );

        Assert.True( s.App.State.Backdrop.IsLive );
        Assert.IsType<InheritBackground>( s.Scene.Background );
        Assert.Single( s.Scene.Shapes );
        Assert.Equal( "Go live", s
            .Session.Histories[s.Scene.Id]
            .Undo[^1].Label );

        s.Command( CommandNames.Undo );
        Assert.Equal( new BoardBackground( new( 30, 60, 90 ) ), s.Scene.Background );
    }

    /// <summary>Going back to the live desktop with a board's key is a plain switch: a page that kept a colour from before boards keeps it.</summary>
    [Fact]
    public void ABoardsKeyGoesBackToTheLiveDesktopWithoutChangingItsPage( )
    {
        var kinds = SharpMarker.Domain.Kinds.KindCatalog.Create( );
        var start = Scenario.Start( );
        var coloured = DocumentEdits.SetBackground( start.Session, start.Scene.Id, new BoardBackground( new( 30, 60, 90 ) ), kinds ).Value;

        var s = Scenario.Start( session: coloured );
        var page = s.Scene;

        s
            .Key( TestKeys.CtrlW )
            .Key( TestKeys.CtrlW );

        Assert.Same( page, s.Scene );
        Assert.Single( s.Session.Histories[page.Id].Undo );
    }

    /// <summary>The live desktop's key ends a freeze still being captured: the redaction waiting for it is kept as Secure, and none follows.</summary>
    [Fact]
    public void TheLiveDesktopsKeyEndsAFreezeStillBeingCaptured( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );

        s.Key( TestKeys.CtrlShiftT );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( new( new string( 'e', 64 ) ), true ), new byte[] { 1 } ) );

        Assert.Equal( RedactionMode.Secure, Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) )
            .Mode );

        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.True( s.App.State.Backdrop.IsLive );
    }

    /// <summary>A picture imported on the live desktop opens on Whiteboard, and Whiteboard's key then goes back to the live desktop.</summary>
    [Fact]
    public void AnImportedPictureRemembersTheBoardItCameFrom( )
    {
        var s = Scenario
            .Start( )
            .Key( TestKeys.CtrlB )
            .Key( TestKeys.CtrlShiftT );

        s.PressDefaultKey( CommandNames.PasteImageScene, "Ctrl+Shift+V" );
        var asset = new AssetInfo( new( new string( 'f', 64 ) ), "image/png", 400, 200, 10 );
        s.Complete( s
            .Effects.OfType<ClipboardRead>( )
            .Last( ), new ImportedImage( asset, new byte[] { 1, 2, 3 }, "Pasted image" ) );

        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        s.Key( TestKeys.CtrlW );

        Assert.Equal( BoardId.Overlay, s.Scene.Board );
    }

    /// <summary>A new text that is still being typed is finished on its page before the board changes, and the switch keeps it.</summary>
    [Fact]
    public void ABoardSwitchKeepsTheTextFinishedOnTheWay( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "typed" );

        var page = s.Scene.Id;

        s.Effects.AddRange( s.App.ApplyStart( "whiteboard" )
            .Effects );

        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        var desktop = s.Session.Document.Scenes.Single( item => item.Id == page );
        Assert.Equal( "typed", Assert.IsType<TextShape>( Assert.Single( desktop.Shapes ) )
            .Text );
    }

    /// <summary>
    /// At the page limit, a board without pages does not open: nothing changes, the notice says why, and a stroke being drawn goes on to be
    /// drawn.
    /// </summary>
    [Fact]
    public void AnEmptyBoardDoesNotOpenAtThePageLimit( )
    {
        var s = Scenario.Start( );
        while ( !DocumentEdits.Full( s.Session.Document ) )
        {
            s.Command( CommandNames.NewScene );
        }

        var before = s.Session;
        s
            .Press( 200, 200 )
            .Move( 260, 240 )
            .Key( TestKeys.CtrlB );

        Assert.Same( before, s.Session );
        Assert.Equal( "Page limit of 100 reached", s.App.State.Notices.Text );
        s.Release( );
        Assert.Single( s.Scene.Shapes );
    }

    /// <summary>The first and last page are the board's own, whatever stands before or after it on other boards.</summary>
    [Fact]
    public void PageKeysStayOnTheShownBoard( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Key( TestKeys.CtrlW )
            .Command( CommandNames.NewScene );

        var second = s.Scene.Id;

        s.Command( CommandNames.PreviousScene );
        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        Assert.False( s.App.Availability( CommandNames.PreviousScene )
            .Available );

        Assert.True( s.App.Availability( CommandNames.NextScene )
            .Available );

        s.Command( CommandNames.NextScene );
        Assert.Equal( second, s.Scene.Id );
        Assert.False( s.App.Availability( CommandNames.NextScene )
            .Available );
    }
}
