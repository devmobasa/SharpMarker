using System.Collections.Immutable;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed partial class BoardTests
{
    [Fact]
    public void ANewSessionHasTheBuiltInBoardsAndOpensOnItsStartBoard( )
    {
        var overlay = Session.Create( ).Document;

        var white = Session.Create( start: BoardId.Whiteboard ).Document;

        Assert.Equal( [BoardId.Overlay, BoardId.Whiteboard, BoardId.Blackboard], overlay.Boards.Select( board => board.Id ) );
        Assert.Equal( BoardId.Overlay, Assert.Single( overlay.Scenes )
            .Board );

        Assert.Equal( [BoardId.Overlay, BoardId.Whiteboard], white.Scenes.Select( page => page.Board ) );
        Assert.Equal( (BoardId.Whiteboard, white.Scenes[1].Id), (white.ActiveBoard.Id, white.ActiveScene) );
        Assert.Null( white.FindBoard( BoardId.Blackboard )!.ActivePage );
        Assert.Empty( DocumentValidator.Validate( overlay, Kinds ) );
        Assert.Empty( DocumentValidator.Validate( white, Kinds ) );
    }

    /// <summary>A board without pages gets its first when it is opened; another opens where it was left.</summary>
    [Fact]
    public void SwitchingOpensABoardAtItsActivePageAndGivesAnEmptyBoardItsFirst( )
    {
        var session = Session.Create( );
        var overlay = session.Document.ActiveScene;

        var white = BoardEdits.Switch( session, BoardId.Whiteboard ).Value;

        var page = Assert.Single( white.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.Equal( (page.Id, "Page 1"), (white.Document.ActiveScene, page.Name) );
        Assert.Empty( white.Histories[page.Id].Undo );

        var back = BoardEdits.Switch( white, BoardId.Overlay ).Value;

        Assert.Equal( overlay, back.Document.ActiveScene );
        Assert.Equal( page.Id, BoardEdits.Switch( back, BoardId.Whiteboard )
            .Value.Document.ActiveScene );

        Assert.Equal( EditRefusal.NoChange, BoardEdits.Switch( back, BoardId.Overlay )
            .Refusal );

        Assert.Equal( EditRefusal.MissingTarget, BoardEdits.Switch( back, new( "gone" ) )
            .Refusal );

        Assert.Empty( DocumentValidator.Validate( back.Document, Kinds ) );
    }

    /// <summary>At the page limit, opening an empty board changes nothing at all.</summary>
    [Fact]
    public void OpeningAnEmptyBoardAtThePageLimitIsRefusedWholly( )
    {
        var session = Session.Create( );
        while ( !DocumentEdits.Full( session.Document ) )
        {
            session = DocumentEdits.Create( session ).Value;
        }

        var refused = BoardEdits.Switch( session, BoardId.Blackboard );

        Assert.Equal( EditRefusal.SceneLimit, refused.Refusal );
        Assert.Same( session, refused.Value );
        Assert.Same( session, DocumentEdits.Create( session, BoardId.Whiteboard )
            .Value );
    }

    /// <summary>A page with nothing drawn is blank on plain paper, but not on paper worth printing as it is, such as a grid.</summary>
    [Fact]
    public void AnEmptyPageOnPaperIsNotBlank( )
    {
        var session = BoardEdits.Switch( Session.Create( ), BoardId.Whiteboard ).Value;

        Assert.True( session.Document.IsBlank( session.Document.Active ) );

        var graph = BoardEdits.Edit( session,
                session.Document.ActiveBoard with { Look = session.Document.ActiveBoard.Look with { Paper = new( PaperKind.Grid, 24 ) } } ).Value;

        Assert.False( graph.Document.IsBlank( graph.Document.Active ) );
    }

    /// <summary>
    /// A new page on a board not shown goes after that board's active page, or is the first on a board without pages, and is shown: one page
    /// each time.
    /// </summary>
    [Fact]
    public void ANewPageOnABoardGoesAfterItsActivePageAndIsShown( )
    {
        var session = DocumentEdits.Create( BoardEdits.Switch( Session.Create( ), BoardId.Whiteboard )
                .Value ).Value;

        var first = session
            .Document.PagesOf( BoardId.Whiteboard )
            .First( ).Id;

        session = BoardEdits.Switch( session with { Document = session.Document.Activate( first ) }, BoardId.Overlay ).Value;

        var white = DocumentEdits.Create( session, BoardId.Whiteboard ).Value;

        var black = DocumentEdits.Create( session, BoardId.Blackboard ).Value;

        Assert.Equal( ["Page 1", "Page 3", "Page 2"], white
            .Document.PagesOf( BoardId.Whiteboard )
            .Select( page => page.Name ) );

        Assert.Equal( "Page 3", white.Document.Active.Name );
        Assert.Equal( "Page 1", Assert.Single( black.Document.PagesOf( BoardId.Blackboard ) )
            .Name );

        Assert.Equal( BoardId.Blackboard, black.Document.Active.Board );
        Assert.Equal( EditRefusal.MissingTarget, DocumentEdits.Create( session, new( "gone" ) )
            .Refusal );

        Assert.Empty( DocumentValidator.Validate( white.Document, Kinds ) );
        Assert.Empty( DocumentValidator.Validate( black.Document, Kinds ) );
    }

    /// <summary>New pages, moves and the previous and next page all stay on the shown page's board.</summary>
    [Fact]
    public void PageEditsStayOnTheirBoard( )
    {
        var session = BoardEdits.Switch( Session.Create( ), BoardId.Whiteboard ).Value;

        var first = session.Document.ActiveScene;
        session = DocumentEdits.Create( session ).Value;

        var second = session.Document.Active;
        session = BoardEdits.Switch( session, BoardId.Overlay ).Value;

        session = DocumentEdits.Create( session ).Value;

        session = BoardEdits.Switch( session, BoardId.Whiteboard ).Value;

        Assert.Equal( (BoardId.Whiteboard, "Page 2"), (second.Board, second.Name) );
        Assert.Equal( [first, second.Id], session
            .Document.PagesOf( BoardId.Whiteboard )
            .Select( page => page.Id ) );

        Assert.Equal( second.Id, session.Document.ActiveScene );

        var moved = DocumentEdits.Reorder( session, second.Id, -1 ).Value;

        Assert.Equal( [second.Id, first], moved
            .Document.PagesOf( BoardId.Whiteboard )
            .Select( page => page.Id ) );

        Assert.Equal( session.Document.PagesOf( BoardId.Overlay ), moved.Document.PagesOf( BoardId.Overlay ) );
        Assert.Equal( EditRefusal.NoChange, DocumentEdits.Reorder( moved, second.Id, -1 )
            .Refusal );

        Assert.Equal( (1, 2), session.Document.PagePlace( second ) );
    }

    /// <summary>
    /// A deleted page's board goes on with the next page, else the one before; a board left without pages is empty, and the live desktop is
    /// shown.
    /// </summary>
    [Fact]
    public void DeletingAPageLeavesItsBoardOnTheNextOrPreviousPageOrEmpty( )
    {
        var session = BoardEdits.Switch( Session.Create( ), BoardId.Whiteboard ).Value;

        var first = session.Document.ActiveScene;
        session = DocumentEdits.Create( session ).Value;

        var second = session.Document.ActiveScene;

        var once = DocumentEdits.Delete( session, second, DateTimeOffset.UnixEpoch ).Value;

        Assert.Equal( first, once.Document.ActiveScene );
        var emptied = DocumentEdits.Delete( once, first, DateTimeOffset.UnixEpoch ).Value;

        Assert.Empty( emptied.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.Null( emptied.Document.FindBoard( BoardId.Whiteboard )!.ActivePage );
        Assert.Equal( BoardId.Overlay, emptied.Document.ActiveBoard.Id );
        Assert.Equal( 2, emptied.Document.DeletedScenes.Length );
        Assert.Empty( DocumentValidator.Validate( emptied.Document, Kinds ) );
    }

    /// <summary>
    /// A deleted page comes back onto its own board while that board is live; a picture whose board is gone comes back onto Whiteboard rather
    /// than over the live desktop, and every snapshot in its history goes with it.
    /// </summary>
    [Fact]
    public void ARestoredPageGoesBackToItsBoardOrOffTheLiveDesktop( )
    {
        var asset = new AssetInfo( new( new string( 'a', 64 ) ), "image/png", 10, 10, 100 );
        var cork = new Board( new( "cork" ), "Cork", BoardLook.Solid( new( 200, 160, 100 ) ), null, BoardPen.Keep, false );
        var session = Session.Create( );
        session = session with
        {
            Document = session.Document with { Boards = session.Document.Boards.Add( cork ), Assets = session.Document.Assets.Add( asset.Id, asset ) }
        };

        session = BoardEdits.Switch( session, cork.Id ).Value;

        var page = session.Document.Active;
        var picture = page with { Background = new ImageBackground( asset.Id ) { Frame = new( 0, 0, 10, 10 ) } };
        session = HistoryEdits.Commit( session, page.Id, picture, "Picture", Kinds ).Value;

        session = DocumentEdits.Delete( session, page.Id, DateTimeOffset.UnixEpoch ).Value;

        var home = DocumentEdits.Restore( session, Kinds ).Value;

        Assert.Equal( cork.Id, home.Document.Active.Board );

        var orphaned = session with { Document = session.Document with { Boards = session.Document.Boards.RemoveAll( board => board.Id == cork.Id ) } };
        var restored = DocumentEdits.Restore( orphaned, Kinds ).Value;

        Assert.Equal( (BoardId.Whiteboard, page.Id), (restored.Document.Active.Board, restored.Document.ActiveScene) );
        var step = Assert.Single( restored.Histories[page.Id].Undo );
        Assert.Equal( (BoardId.Whiteboard, BoardId.Whiteboard), (step.Before.Board, step.After.Board) );
        Assert.Empty( DocumentValidator.Validate( restored.Document, Kinds ) );
    }

    /// <summary>The bin keeps ten pages: the eleventh deletion lets the oldest go with its history and where it was moved to.</summary>
    [Fact]
    public void EvictingTheOldestDeletedPageLetsItsOffsetGo( )
    {
        var session = Session.Create( );
        var first = session.Document.ActiveScene;
        session = session with { PageOffsets = ImmutableDictionary<SceneId, Vector2>.Empty.Add( first, new( 30, 0 ) ) };
        for ( var deletion = 0; deletion <= DocumentEdits.DeletedLimit; deletion++ )
        {
            session = DocumentEdits.Delete( session, session.Document.ActiveScene, DateTimeOffset.UnixEpoch ).Value;
        }

        Assert.DoesNotContain( session.Document.DeletedScenes, deleted => deleted.Scene.Id == first );
        Assert.False( session.Histories.ContainsKey( first ) );
        Assert.Empty( session.PageOffsets );
        Assert.Empty( DocumentValidator.ValidateSession( session, Kinds ) );
    }

    /// <summary>
    /// A built-in board that is missing comes back empty; a deleted board that held its id keeps its pages and their histories under an id of its
    /// own.
    /// </summary>
    [Fact]
    public void ABuiltInBoardComesBackBesideADeletedBoardThatHeldItsId( )
    {
        var session = BoardEdits.Switch( Session.Create( ), BoardId.Whiteboard ).Value;

        var page = session.Document.Active;
        var drawn = page with { Shapes = [DocumentContractTests.Box( )] };
        session = HistoryEdits.Commit( session, page.Id, drawn, "Draw", Kinds ).Value;

        var whiteboard = session.Document.FindBoard( BoardId.Whiteboard )!;
        session = session with
        {
            Document = (session.Document with
            {
                Boards = session.Document.Boards.Remove( whiteboard ),
                Scenes = session.Document.Scenes.RemoveAll( item => item.Id == page.Id ),
                DeletedBoards = [new( whiteboard, 1, [drawn], DateTimeOffset.UnixEpoch )]
            }).Activate( session
                .Document.PagesOf( BoardId.Overlay )
                .Single( )
                .Id )
        };

        var restored = BoardEdits.WithBuiltIn( session, BoardId.Whiteboard ).Value;

        var fresh = restored.Document.FindBoard( BoardId.Whiteboard )!;
        Assert.Equal( (BoardTemplates.Whiteboard.Look, ( SceneId? ) null), (fresh.Look, fresh.ActivePage) );
        var kept = Assert.Single( restored.Document.DeletedBoards );
        Assert.Equal( "whiteboard-2", kept.Board.Id.Value );
        Assert.Equal( kept.Board.Id, Assert.Single( kept.Pages )
            .Board );

        Assert.All( restored.Histories[page.Id].Undo, step => Assert.Equal( (kept.Board.Id, kept.Board.Id), (step.Before.Board, step.After.Board) ) );
        Assert.Empty( DocumentValidator.ValidateSession( restored, Kinds ) );
    }

    /// <summary>A built-in board that is missing does not come back once the boards are at their limit.</summary>
    [Fact]
    public void ABuiltInBoardDoesNotComeBackPastTheBoardLimit( )
    {
        var session = Session.Create( );
        var spare = Enumerable
            .Range( 1, DocumentValidator.BoardLimit - 2 )
            .Select( n => BoardTemplates.Blackboard with { Id = new( "board-" + n ) } );

        session = session with
        {
            Document = session.Document with { Boards = [.. session.Document.Boards.Where( board => board.Id != BoardId.Whiteboard ), .. spare] }
        };

        Assert.Equal( DocumentValidator.BoardLimit, session.Document.Boards.Length );

        var refused = BoardEdits.WithBuiltIn( session, BoardId.Whiteboard );

        Assert.Equal( EditRefusal.BoardLimit, refused.Refusal );
        Assert.Same( session, refused.Value );
    }

    /// <summary>A page whose history holds a picture is not restored over the live desktop, even when it shows none now.</summary>
    [Fact]
    public void APageWithAPictureInItsHistoryIsNotRestoredOverTheLiveDesktop( )
    {
        var asset = new AssetInfo( new( new string( 'a', 64 ) ), "image/png", 10, 10, 100 );
        var session = BoardEdits.Switch( Session.Create( ), BoardId.Blackboard ).Value;

        session = session with { Document = session.Document with { Assets = session.Document.Assets.Add( asset.Id, asset ) } };
        var page = session.Document.Active;
        var picture = page with { Background = new ImageBackground( asset.Id ) { Frame = new( 0, 0, 10, 10 ) } };
        session = HistoryEdits.Commit( session, page.Id, picture, "Picture", Kinds ).Value;

        session = HistoryEdits.Commit( session, page.Id, page, "Inherit", Kinds ).Value;

        session = DocumentEdits.Delete( session, page.Id, DateTimeOffset.UnixEpoch ).Value;

        var gone = session with { Document = session.Document with { Boards = session.Document.Boards.RemoveAll( board => board.Id == BoardId.Blackboard ) } };
        Assert.Equal( BoardId.Overlay, gone.Document.ActiveBoard.Id );

        var restored = DocumentEdits.Restore( gone, Kinds ).Value;

        Assert.Equal( BoardId.Whiteboard, restored.Document.Active.Board );
        Assert.Empty( DocumentValidator.Validate( restored.Document, Kinds ) );
    }
}
