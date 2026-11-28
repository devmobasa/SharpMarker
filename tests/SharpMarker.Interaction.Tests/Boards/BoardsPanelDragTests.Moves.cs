using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.BoardsPanelTests;

namespace SharpMarker.Interaction.Tests;

public sealed partial class BoardsPanelDragTests
{
    /// <summary>A page dragged onto another board moves there; the page shown stays shown and the panel stays open.</summary>
    [Fact]
    public void APageDraggedOntoAnotherBoardMovesThere( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.ToggleSceneList );

        Drag( s, Node( s, TestNodeNames.BoardsCard, "2. Page 2" ), Node( s, TestNodeNames.BoardsBoard, "Whiteboard" ) );

        Assert.Equal( "Page 2", Assert.Single( s.Session.Document.PagesOf( BoardId.Whiteboard ) )
            .Name );

        Assert.Equal( ["1. Page 1", "+ New page"], Cards( s ) );
        Assert.Equal( "Page 1", s.Scene.Name );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
    }

    /// <summary>Alt held as the page is let go copies it, and says so while it is dragged.</summary>
    [Fact]
    public void AltCopiesAPageDraggedOntoAnotherBoard( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        var card = Node( s, TestNodeNames.BoardsCard, "2. Page 2" );
        var board = Node( s, TestNodeNames.BoardsBoard, "Whiteboard" );

        Hold( s, card, board );
        Assert.Equal( "Move Page 2 to Whiteboard · Alt copies", Footer( s ) );
        Assert.False( Card( s, "2. Page 2" )
            .Enabled );

        Assert.True( (( WidgetVisual ) Node( s, TestNodeNames.BoardsBoard, "Whiteboard" )
            .Payload).Pressed );

        s.Move( board.Bounds.Center.X, board.Bounds.Center.Y + 1, Modifiers.Alt );
        Assert.Equal( "Copy Page 2 to Whiteboard", Footer( s ) );
        s.Release( Modifiers.Alt );

        Assert.Equal( "Page 2", Assert.Single( s.Session.Document.PagesOf( BoardId.Whiteboard ) )
            .Name );

        Assert.Equal( ["1. Page 1", "2. Page 2", "+ New page"], Cards( s ) );
    }

    /// <summary>A page dragged onto another of its board's pages takes its place, those between moving back one.</summary>
    [Fact]
    public void APageDraggedOntoAnotherTakesItsPlace( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        Drag( s, Node( s, TestNodeNames.BoardsCard, "1. Page 1" ), Node( s, TestNodeNames.BoardsCard, "3. Page 3" ) );
        Assert.Equal( ["1. Page 2", "2. Page 3", "3. Page 1", "+ New page"], Cards( s ) );

        Drag( s, Node( s, TestNodeNames.BoardsCard, "3. Page 1" ), Node( s, TestNodeNames.BoardsCard, "1. Page 2" ) );
        Assert.Equal( ["1. Page 1", "2. Page 2", "3. Page 3", "+ New page"], Cards( s ) );
    }

    /// <summary>A board dragged onto another takes its place among those listed beside it; a pinned one does not go among the others.</summary>
    [Fact]
    public void ABoardDraggedOntoAnotherTakesItsPlaceAmongThoseBesideIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleSceneList );

        Drag( s, Node( s, TestNodeNames.BoardsBoard, "Blackboard" ), Node( s, TestNodeNames.BoardsBoard, "Transparent" ) );
        Assert.Equal( ["Blackboard", "Transparent", "Whiteboard", "New board"], BoardsPanelTests.Boards( s ) );

        s.Command( CommandNames.PinBoard, BoardId.Whiteboard );
        Hold( s, Node( s, TestNodeNames.BoardsBoard, "Whiteboard" ), Node( s, TestNodeNames.BoardsBoard, "Transparent" ) );
        Assert.Equal( "Drop Whiteboard among the boards beside it · Esc cancels", Footer( s ) );
        Assert.False( (( WidgetVisual ) Node( s, TestNodeNames.BoardsBoard, "Transparent" )
            .Payload).Pressed );

        s.Release( );
        Assert.Equal( ["Whiteboard", "Blackboard", "Transparent", "New board"], BoardsPanelTests.Boards( s ) );
    }

    /// <summary>A change to the session under a drag, even to a board not shown, ends it: letting go after moves nothing.</summary>
    [Fact]
    public void AChangeUnderADragEndsIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        var chalk = s.Session.Document.FindBoard( BoardId.Blackboard )! with { Name = "Chalk" };
        Hold( s, Node( s, TestNodeNames.BoardsCard, "2. Page 2" ), Node( s, TestNodeNames.BoardsBoard, "Whiteboard" ) )
            .Command( CommandNames.EditBoard, chalk );

        s.Release( );

        Assert.Empty( s.Session.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.Equal( 2, s
            .Session.Document.PagesOf( BoardId.Overlay )
            .Count( ) );
    }

    /// <summary>A press that moves less than a drag's start is still a click: on a page it shows the page.</summary>
    [Fact]
    public void AShortMoveIsStillAClick( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.ToggleSceneList );

        var card = Node( s, TestNodeNames.BoardsCard, "2. Page 2" ).Bounds.Center;

        s
            .Press( card.X, card.Y )
            .Move( card.X + 3, card.Y + 3 )
            .Release( );

        Assert.Equal( "Page 2", s.Scene.Name );
    }

    /// <summary>Escape during a drag, or letting go anywhere it cannot go, leaves everything as it was and the panel open.</summary>
    [Fact]
    public void EscapeOrLettingGoElsewhereLeavesEverythingAsItWas( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        Hold( s, Node( s, TestNodeNames.BoardsCard, "2. Page 2" ), Node( s, TestNodeNames.BoardsBoard, "Whiteboard" ) )
            .Key( TestKeys.Escape )
            .Release( );

        Assert.Empty( s.Session.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );

        Drag( s, Node( s, TestNodeNames.BoardsCard, "2. Page 2" ), s
            .App.Build( )
            .Single( node => node.Key.Owner == "boards:header" ) );

        Assert.Empty( s.Session.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.Equal( ["1. Page 1", "2. Page 2", "+ New page"], Cards( s ) );
    }

    /// <summary>While a filter is typed, a page goes only to another board: the order of the pages it hides is not shown.</summary>
    [Fact]
    public void AFilteredPageGoesOnlyToAnotherBoard( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList )
            .Text( "e" );

        Drag( s, Node( s, TestNodeNames.BoardsCard, "1. Page 1" ), Node( s, TestNodeNames.BoardsCard, "2. Page 2" ) );
        Assert.Equal( ["Page 1", "Page 2"], s
            .Session.Document.PagesOf( BoardId.Overlay )
            .Select( page => page.Name ) );

        Drag( s, Node( s, TestNodeNames.BoardsCard, "1. Page 1" ), Node( s, TestNodeNames.BoardsBoard, "Whiteboard" ) );
        Assert.Equal( "Page 1", Assert.Single( s.Session.Document.PagesOf( BoardId.Whiteboard ) )
            .Name );
    }

    /// <summary>A copy over the page limit says why while it is dragged, and letting go copies nothing.</summary>
    [Fact]
    public void ACopyOverThePageLimitSaysWhyAndCopiesNothing( )
    {
        var s = Scenario.Start( );
        while ( !DocumentEdits.Full( s.Session.Document ) )
        {
            s.Command( CommandNames.NewScene );
        }

        s
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Home );

        var board = Node( s, TestNodeNames.BoardsBoard, "Whiteboard" );
        Hold( s, Node( s, TestNodeNames.BoardsCard, "1. Page 1" ), board );
        s.Move( board.Bounds.Center.X, board.Bounds.Center.Y + 1, Modifiers.Alt );

        Assert.Equal( "Page limit of " + DocumentEdits.SceneLimit + " reached", Footer( s ) );
        s.Release( Modifiers.Alt );
        Assert.Empty( s.Session.Document.PagesOf( BoardId.Whiteboard ) );
    }

    /// <summary>The secondary button during a drag waits: it opens no menu and browses no board, and letting go still drops.</summary>
    [Fact]
    public void TheSecondaryButtonWaitsDuringADrag( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        var board = Node( s, TestNodeNames.BoardsBoard, "Whiteboard" );

        Hold( s, Node( s, TestNodeNames.BoardsCard, "2. Page 2" ), board )
            .Press( board.Bounds.Center.X, board.Bounds.Center.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
        s.Release( );

        Assert.Equal( "Page 2", Assert.Single( s.Session.Document.PagesOf( BoardId.Whiteboard ) )
            .Name );
    }

    /// <summary>The wheel during a drag moves the list under the pointer: the target lit, and where it goes, is the card under it now.</summary>
    [Fact]
    public void TheWheelDuringADragAimsAtWhatIsUnderThePointer( )
    {
        var s = Scenario.Start( );
        for ( var page = 1; page < 16; page++ )
        {
            s.Command( CommandNames.NewScene );
        }

        s
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Home );

        Hold( s, Node( s, TestNodeNames.BoardsCard, "1. Page 1" ), Node( s, TestNodeNames.BoardsCard, "2. Page 2" ) )
            .Scroll( -1 );

        var lit = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.BoardsCard && node.Payload is WidgetVisual { Pressed: true } );

        var place = int.Parse( (( WidgetVisual ) lit.Payload)
            .Label.Split( '.' )[0], System.Globalization.CultureInfo.InvariantCulture );

        s.Release( );

        Assert.NotEqual( 2, place );
        Assert.Equal( "Page 1", s
            .Session.Document.PagesOf( BoardId.Overlay )
            .ElementAt( place - 1 )
            .Name );
    }

    /// <summary>A press is held by its page: when that page goes before the press becomes a drag, nothing is dragged in its place.</summary>
    [Fact]
    public void APageGoneUnderAPressIsNotReplacedByAnother( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.ToggleSceneList );

        var card = Node( s, TestNodeNames.BoardsCard, "2. Page 2" ).Bounds.Center;

        var board = Node( s, TestNodeNames.BoardsBoard, "Whiteboard" ).Bounds.Center;

        s
            .Press( card.X, card.Y )
            .Key( TestKeys.Delete )
            .Move( board.X, board.Y )
            .Release( );

        Assert.Empty( s.Session.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.Contains( "Page 3", s
            .Session.Document.PagesOf( BoardId.Overlay )
            .Select( page => page.Name ) );
    }

    /// <summary>Alt pressed or let go while the pointer stays changes what the footer says, as letting go then does.</summary>
    [Fact]
    public void AltPressedOrLetGoWithoutMovingChangesWhatADropDoes( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        Hold( s, Node( s, TestNodeNames.BoardsCard, "2. Page 2" ), Node( s, TestNodeNames.BoardsBoard, "Whiteboard" ) )
            .Send( new KeyEvent( 0, ( KeyCode ) 0xffe9, "", true, false, Modifiers.None ) );

        Assert.Equal( "Copy Page 2 to Whiteboard", Footer( s ) );
        s.Send( new KeyEvent( 0, ( KeyCode ) 0xffe9, "", false, false, Modifiers.Alt ) );
        Assert.Equal( "Move Page 2 to Whiteboard · Alt copies", Footer( s ) );
        s.Release( );

        Assert.Single( s.Session.Document.PagesOf( BoardId.Overlay ) );
        Assert.Single( s.Session.Document.PagesOf( BoardId.Whiteboard ) );
    }

    /// <summary>Text typed during a drag, as an input method commits it, waits too: the filter stays and the drag goes on.</summary>
    [Fact]
    public void TextDuringADragWaits( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        Hold( s, Node( s, TestNodeNames.BoardsCard, "2. Page 2" ), Node( s, TestNodeNames.BoardsBoard, "Whiteboard" ) )
            .Text( "x" )
            .Release( );

        Assert.Equal( "Page 2", Assert.Single( s
                .Session.Document.PagesOf( BoardId.Overlay )
                .Skip( 1 )
                .Concat( s.Session.Document.PagesOf( BoardId.Whiteboard ) ) )
            .Name );

        Assert.Equal( "Type to filter", (( WidgetVisual ) s
            .App.Build( )
            .Single( node => node.Key.Owner == "boards:header" )
            .Payload).Detail );
    }

    /// <summary>A drag between two clicks on a board keeps them from being a double-click: the second only focuses it.</summary>
    [Fact]
    public void ADragBetweenTwoClicksIsNoDoubleClick( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleSceneList );

        var blackboard = Node( s, TestNodeNames.BoardsBoard, "Blackboard" ).Bounds.Center;

        s
            .Press( blackboard.X, blackboard.Y )
            .Release( );

        Drag( s, Node( s, TestNodeNames.BoardsBoard, "Blackboard" ), Node( s, TestNodeNames.BoardsBoard, "Transparent" ) );
        var moved = Node( s, TestNodeNames.BoardsBoard, "Blackboard" ).Bounds.Center;

        s
            .Press( moved.X, moved.Y )
            .Release( );

        Assert.Equal( BoardId.Overlay, s.Scene.Board );
    }

    /// <summary>
    /// A page put in another place keeps the focus, even when the wheel took the focus elsewhere during the drag: Delete after deletes it.
    /// </summary>
    [Fact]
    public void APageReorderedKeepsTheFocusThroughTheWheel( )
    {
        var s = Scenario.Start( );
        for ( var page = 1; page < 16; page++ )
        {
            s.Command( CommandNames.NewScene );
        }

        s
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Home );

        Hold( s, Node( s, TestNodeNames.BoardsCard, "1. Page 1" ), Node( s, TestNodeNames.BoardsCard, "2. Page 2" ) )
            .Scroll( -3 );

        s
            .Release( )
            .Key( TestKeys.Delete );

        Assert.DoesNotContain( "Page 1", s
            .Session.Document.PagesOf( BoardId.Overlay )
            .Select( page => page.Name ) );

        Assert.Equal( 15, s
            .Session.Document.PagesOf( BoardId.Overlay )
            .Count( ) );
    }
}
