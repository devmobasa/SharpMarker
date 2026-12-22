using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.BoardsPanelTests;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Managing boards and pages from the boards and pages panel: their menus, F2, Delete and Alt with an arrow act on the focused board or page,
/// shown or not, and a change to one that is not shown leaves what is in progress on the shown page alone.
/// </summary>
public sealed class BoardsPanelManagingTests
{
    /// <summary>A board or page change given its target acts on that one and leaves the page shown alone.</summary>
    [Fact]
    public void ChangesToABoardOrPageNotShownLeaveThePageShown( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ReturnToTransparent );

        var pages = s
            .Session.Document.PagesOf( BoardId.Overlay )
            .Select( page => page.Id )
            .ToArray( );

        var shown = s.Scene.Id;
        var other = pages.First( page => page != shown );

        s
            .Command( CommandNames.PinBoard, BoardId.Blackboard )
            .Command( CommandNames.MoveBoardLater, BoardId.Overlay )
            .Command( CommandNames.DeleteBoard, BoardId.Whiteboard )
            .Command( CommandNames.MovePageToBoard, new PageTransfer( other, BoardId.Blackboard ) );

        Assert.Equal( shown, s.Scene.Id );
        Assert.True( s.Session.Document.FindBoard( BoardId.Blackboard )!.Pinned );
        Assert.Null( s.Session.Document.FindBoard( BoardId.Whiteboard ) );
        Assert.Equal( BoardId.Blackboard, s.Session.Document.Scenes.Single( page => page.Id == other )
            .Board );

        Assert.Equal( "Moved Page 1 to Blackboard", s.App.State.Notices.Text );
    }

    [Fact]
    public void F2RenamesTheFocusedPageAndItKeepsTheFocus( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Right );

        s
            .Key( "F2" )
            .Text( "Budget" )
            .Key( TestKeys.Enter );

        Assert.Equal( "Budget", s.Session.Document.Scenes[1].Name );
        Assert.Equal( "Page 1", s.Scene.Name );
        Assert.Equal( "2. Budget", Focused( s, TestNodeNames.BoardsCard ) );
    }

    /// <summary>An empty name is not given: the prompt stays open and says why.</summary>
    [Fact]
    public void ARenameToNothingKeepsThePromptOpen( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Tab )
            .Key( TestKeys.Down )
            .Key( "F2" );

        s
            .Key( TestKeys.Backspace )
            .Key( TestKeys.Enter );

        Assert.Contains( "rename-board", s.Surfaces );
        Assert.Equal( "A name needs at least one character", s.App.State.Notices.Text );
        s
            .Text( "Chalk" )
            .Key( TestKeys.Enter );

        Assert.Equal( "Chalk", s.Session.Document.FindBoard( BoardId.Whiteboard )!.Name );
        Assert.Equal( "Chalk", Focused( s, TestNodeNames.BoardsBoard ) );
    }

    /// <summary>Delete deletes the focused page, and the focus goes to the next page, else the one before.</summary>
    [Fact]
    public void DeleteDeletesThePageAndTheFocusGoesToTheNextElseThePrevious( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Right );

        s.Key( TestKeys.Delete );
        Assert.Equal( ["1. Page 1", "2. Page 3", "+ New page"], Cards( s ) );
        Assert.Equal( "2. Page 3", Focused( s, TestNodeNames.BoardsCard ) );

        s.Key( TestKeys.Delete );
        Assert.Equal( "1. Page 1", Focused( s, TestNodeNames.BoardsCard ) );
        Assert.Equal( "Page 1", s.Scene.Name );
    }

    /// <summary>Delete on a board asks first, naming its pages; only its Delete row deletes it, and the focus goes to the next board.</summary>
    [Fact]
    public void DeleteOnABoardAsksFirst( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ReturnToTransparent )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Tab )
            .Key( TestKeys.Down );

        s
            .Key( TestKeys.Delete )
            .Key( TestKeys.Delete, repeat: true );

        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
        Assert.NotNull( s.Session.Document.FindBoard( BoardId.Whiteboard ) );
        var row = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Label: "Delete Whiteboard and its 2 pages" } );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );

        Assert.Null( s.Session.Document.FindBoard( BoardId.Whiteboard ) );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.Equal( "Blackboard", Focused( s, TestNodeNames.BoardsBoard ) );
    }

    /// <summary>Alt with an arrow moves the focused page, which keeps the focus; a board moves only among those listed beside it.</summary>
    [Fact]
    public void AltWithAnArrowMovesTheFocusedPageOrBoard( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Home );

        s.Key( "Alt+Down" );
        Assert.Equal( ["1. Page 2", "2. Page 1", "3. Page 3", "+ New page"], Cards( s ) );
        Assert.Equal( "2. Page 1", Focused( s, TestNodeNames.BoardsCard ) );

        s
            .Command( CommandNames.PinBoard, BoardId.Blackboard )
            .Key( TestKeys.Tab )
            .Key( TestKeys.Home )
            .Key( "Alt+Down" );

        Assert.Equal( ["Blackboard", "Transparent", "Whiteboard", "New board"], BoardsPanelTests.Boards( s ) );
        Assert.Equal( "Already the last pinned board", s.App.State.Notices.Text );
    }

    /// <summary>
    /// The menu key opens the focused page's menu over the panel; Move to board there moves that page, not the shown one, and the panel stays.
    /// </summary>
    [Fact]
    public void ThePagesMenuMovesThatPageToAnotherBoard( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Right )
            .Key( TestKeys.Menu );

        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
        Press( s, "Move to board" );

        Press( s, "Whiteboard" );

        Assert.Equal( "Page 2", Assert.Single( s.Session.Document.PagesOf( BoardId.Whiteboard ) )
            .Name );

        Assert.Equal( "Page 1", s.Scene.Name );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
    }

    /// <summary>A right click on a board opens its menu where it was pressed; its rows are for that board.</summary>
    [Fact]
    public void ARightClickOnABoardOpensItsMenu( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleSceneList );

        var row = Node( s, TestNodeNames.BoardsBoard, "Blackboard" ).Bounds.Center;

        s
            .Press( row.X, row.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Press( s, "Pin to the top" );

        Assert.True( s.Session.Document.FindBoard( BoardId.Blackboard )!.Pinned );
        Assert.Equal( ["Blackboard", "Transparent", "Whiteboard", "New board"], BoardsPanelTests.Boards( s ) );
        Assert.Equal( BoardId.Overlay, s.Scene.Board );
    }

    /// <summary>The ⋯ button of a card under the pointer opens that page's menu.</summary>
    [Fact]
    public void ACardsMenuButtonOpensItsMenu( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        var card = Node( s, TestNodeNames.BoardsCard, "1. Page 1" ).Bounds;

        s.Move( card.Center.X, card.Center.Y );
        var more = s
            .App.Build( )
            .Single( node => node.Key is { Owner: "boards:card-more", Local: 0 } ).Bounds.Center;

        s
            .Move( more.X, more.Y )
            .Press( more.X, more.Y )
            .Release( );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "menu:summary" && node.Payload is WidgetVisual { Label: "Page 1" } );
        Assert.Equal( "Page 2", s.Scene.Name );
    }

    /// <summary>Edit board… from a board's menu opens the editor over the panel, for that board, and Done comes back to the panel.</summary>
    [Fact]
    public void EditBoardFromItsMenuComesBackToThePanel( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Tab )
            .Key( TestKeys.End )
            .Key( TestKeys.Up )
            .Key( TestKeys.Menu );

        Press( s, "Edit board…" );
        Assert.Contains( TestSurfaceNames.BoardEditor, s.Surfaces );

        s.Key( TestKeys.Enter );

        Assert.DoesNotContain( TestSurfaceNames.BoardEditor, s.Surfaces );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.Equal( "Blackboard", Focused( s, TestNodeNames.BoardsBoard ) );
    }

    /// <summary>A page deleted while its menu is open leaves Move to board with nowhere to go, never the shown page in its place.</summary>
    [Fact]
    public void AGonePagesMenuMovesNothing( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Right )
            .Key( TestKeys.Menu );

        var gone = s.Session.Document.Scenes[1].Id;

        s.Command( CommandNames.DeleteScene, gone );
        Press( s, "Move to board" );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Label: "Whiteboard" } );
        Assert.Equal( BoardId.Overlay, s.Scene.Board );
    }

    /// <summary>A page or board renamed so the filter no longer finds it keeps the focus, and the filter goes so it shows.</summary>
    [Fact]
    public void ARenameOutOfTheFilterKeepsTheFocusAndClearsTheFilter( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.ToggleSceneList )
            .Text( "page 2" );

        s
            .Key( "F2" )
            .Text( "Budget" )
            .Key( TestKeys.Enter );

        Assert.Equal( "2. Budget", Focused( s, TestNodeNames.BoardsCard ) );
        Assert.Contains( "1. Page 1", Cards( s ) );

        s
            .Text( "black" )
            .Key( TestKeys.Tab )
            .Key( "F2" )
            .Text( "Chalk" )
            .Key( TestKeys.Enter );

        Assert.Equal( "Chalk", Focused( s, TestNodeNames.BoardsBoard ) );
        Assert.Contains( "Transparent", BoardsPanelTests.Boards( s ) );
    }

    /// <summary>A filter typed with + New page focused moves the focus to the page it finds, which keeps it through a rename.</summary>
    [Fact]
    public void AFilterTypedOnNewPageFocusesThePageItFinds( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.End )
            .Text( "page 2" );

        s
            .Key( "F2" )
            .Text( "Budget" )
            .Key( TestKeys.Enter );

        Assert.Equal( "2. Budget", Focused( s, TestNodeNames.BoardsCard ) );
    }

    /// <summary>Deleting the shown board from the list moves the focus to the next board, not to the board shown in its stead.</summary>
    [Fact]
    public void DeletingTheShownBoardMovesTheFocusToTheNextBoard( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Tab )
            .Key( TestKeys.Delete );

        Press( s, "Delete Whiteboard and its page" );

        Assert.Equal( BoardId.Overlay, s.Scene.Board );
        Assert.Equal( "Blackboard", Focused( s, TestNodeNames.BoardsBoard ) );
    }

    private static void Press( Scenario s, string label )
    {
        var row = s
            .App.Build( )
            .Last( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual visual && visual.Label == label ).Bounds.Center;

        s
            .Press( row.X, row.Y )
            .Release( );
    }
}
