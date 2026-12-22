using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed partial class BoardManagementTests
{
    /// <summary>A new board goes after the shown one with an id and a name of its own, and has no pages until it opens.</summary>
    [Fact]
    public void ANewBoardGoesAfterTheShownOneWithNoPages( )
    {
        var session = BoardEdits.Switch( Session.Create( ), BoardId.Whiteboard ).Value;

        var created = BoardEdits.Create( session, BoardTemplates.Whiteboard with { Name = BoardEdits.NewName( session.Document ) } ).Value;

        var board = created.Document.Boards[2];
        Assert.Equal( ("board-1", "Board 1", ( SceneId? ) null), (board.Id.Value, board.Name, board.ActivePage) );
        Assert.Equal( "board-2", BoardEdits.NewId( created.Document )
            .Value );

        Assert.Equal( "Board 2", BoardEdits.NewName( created.Document ) );
        Assert.Equal( session.Document.ActiveScene, created.Document.ActiveScene );
        Assert.Empty( DocumentValidator.Validate( created.Document, Kinds ) );
    }

    /// <summary>A board started as a definition takes its name, then 2, 3 and on once taken; a blank one is "Board N".</summary>
    [Fact]
    public void ANewBoardIsNamedAfterWhatItStartsAs( )
    {
        var document = Session.Create( ).Document;

        Assert.Equal( "Graph paper", BoardEdits.NewName( document, "Graph paper" ) );
        Assert.Equal( "Whiteboard 2", BoardEdits.NewName( document, "Whiteboard" ) );
        Assert.Equal( "Board 1", BoardEdits.NewName( document ) );
        Assert.Equal( ["Whiteboard", "Blackboard", "Graph paper", "Blueprint"], BoardTemplates.Definitions.Select( board => board.Name ) );
        Assert.All( BoardTemplates.Definitions, board => Assert.True( board.Look.Paper.IsValid && board.Look.Color is not null ) );
    }

    [Fact]
    public void ANewBoardIsRefusedAtTheLimit( )
    {
        var session = Session.Create( );
        for ( var count = session.Document.Boards.Length; count < BoardEdits.DefaultLimit; count++ )
        {
            session = BoardEdits.Create( session, BoardTemplates.Whiteboard ).Value;
        }

        Assert.Equal( EditRefusal.BoardLimit, BoardEdits.Create( session, BoardTemplates.Whiteboard )
            .Refusal );

        Assert.Equal( EditRefusal.BoardLimit, BoardEdits.Create( session, BoardTemplates.Whiteboard, limit: 3 )
            .Refusal );
    }

    /// <summary>A name taken again is numbered and cut to fit 64 characters, never between the halves of a character such as an emoji.</summary>
    [Fact]
    public void ANameTakenAgainIsNumberedAndCutWhole( )
    {
        var name = new string( 'a', 61 ) + "😀x";
        var session = BoardEdits.Create( Session.Create( ), BoardTemplates.Whiteboard with { Name = name } ).Value;

        var next = BoardEdits.NewName( session.Document, name );

        Assert.Equal( new string( 'a', 61 ) + " 2", next );
    }

    [Fact]
    public void ABoardIsRenamedPinnedAndMovedAmongTheBoards( )
    {
        var session = Session.Create( );

        var renamed = BoardEdits.Rename( session, BoardId.Blackboard, "  Chalk  " ).Value;

        var pinned = BoardEdits.Pin( renamed, BoardId.Blackboard, true ).Value;

        var moved = BoardEdits.Reorder( pinned, BoardId.Whiteboard, -1 ).Value;

        Assert.Equal( "Chalk", moved.Document.FindBoard( BoardId.Blackboard )!.Name );
        Assert.Equal( [BoardId.Blackboard, BoardId.Whiteboard, BoardId.Overlay], moved
            .Document.ListedBoards( )
            .Select( board => board.Id ) );

        Assert.Equal( [BoardId.Whiteboard, BoardId.Overlay, BoardId.Blackboard], moved.Document.Boards.Select( board => board.Id ) );

        // A board moves among those listed beside it: the only pinned one has nowhere to go.
        Assert.Equal( EditRefusal.NoChange, BoardEdits.Reorder( pinned, BoardId.Blackboard, -1 )
            .Refusal );

        Assert.Equal( EditRefusal.NoChange, BoardEdits.Reorder( moved, BoardId.Overlay, 1 )
            .Refusal );

        Assert.Equal( EditRefusal.InvalidName, BoardEdits.Rename( session, BoardId.Blackboard, " " )
            .Refusal );

        Assert.Equal( EditRefusal.NoChange, BoardEdits.Pin( pinned, BoardId.Blackboard, true )
            .Refusal );

        Assert.Equal( EditRefusal.NoChange, BoardEdits.Reorder( session, BoardId.Overlay, -1 )
            .Refusal );
    }

    /// <summary>
    /// A board moved several places takes the place of the one it moves to, those between moving back one, among the boards listed beside it;
    /// a page likewise among its own board's pages, whatever pages of other boards lie between. Past the end, nothing moves.
    /// </summary>
    [Fact]
    public void ABoardOrPageMovedSeveralPlacesTakesThePlaceOfTheOneItMovesTo( )
    {
        var session = Session.Create( );

        Assert.Equal( [BoardId.Whiteboard, BoardId.Blackboard, BoardId.Overlay], BoardEdits
            .Reorder( session, BoardId.Overlay, 2 )
            .Value.Document.Boards.Select( board => board.Id ) );

        Assert.Equal( [BoardId.Blackboard, BoardId.Overlay, BoardId.Whiteboard], BoardEdits
            .Reorder( session, BoardId.Blackboard, -2 )
            .Value.Document.Boards.Select( board => board.Id ) );

        Assert.Equal( EditRefusal.NoChange, BoardEdits.Reorder( session, BoardId.Overlay, 3 )
            .Refusal );

        var pages = DocumentEdits.Create( BoardEdits.Switch( DocumentEdits.Create( session )
                    .Value, BoardId.Whiteboard )
                .Value, BoardId.Overlay ).Value;

        var first = pages
            .Document.PagesOf( BoardId.Overlay )
            .First( );

        var moved = DocumentEdits.Reorder( pages, first.Id, 2 ).Value;

        Assert.Equal( ["Page 2", "Page 3", "Page 1"], moved
            .Document.PagesOf( BoardId.Overlay )
            .Select( page => page.Name ) );

        Assert.Equal( ["Page 1", "Page 2", "Page 3"], DocumentEdits
            .Reorder( moved, first.Id, -2 )
            .Value.Document.PagesOf( BoardId.Overlay )
            .Select( page => page.Name ) );

        Assert.Single( moved.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.Equal( EditRefusal.NoChange, DocumentEdits.Reorder( pages, first.Id, 3 )
            .Refusal );
    }

    /// <summary>
    /// A deleted board takes its pages to the bin with their histories and offsets; the live desktop is shown in its place. Restored, it comes
    /// back where it stood, with its pages, and is shown.
    /// </summary>
    [Fact]
    public void ADeletedBoardComesBackWithItsPagesHistoriesAndOffsets( )
    {
        var session = BoardEdits.Switch( Session.Create( ), BoardId.Whiteboard ).Value;

        var page = session.Document.Active;
        session = HistoryEdits.Commit( session, page.Id, page with { Shapes = [DocumentContractTests.Box( )] }, "Draw", Kinds ).Value;

        session = DocumentEdits.Create( session ).Value;

        session = session with { PageOffsets = session.PageOffsets.Add( page.Id, new( 40, 0 ) ) };

        var deleted = BoardEdits.Delete( session, BoardId.Whiteboard, DateTimeOffset.UnixEpoch ).Value;

        Assert.Null( deleted.Document.FindBoard( BoardId.Whiteboard ) );
        Assert.Equal( BoardId.Overlay, deleted.Document.ActiveBoard.Id );
        Assert.Equal( 2, Assert.Single( deleted.Document.DeletedBoards )
            .Pages.Length );

        Assert.Empty( DocumentValidator.ValidateSession( deleted, Kinds ) );
        Assert.Equal( EditRefusal.InvalidValue, BoardEdits.Delete( deleted, BoardId.Overlay, DateTimeOffset.UnixEpoch )
            .Refusal );

        var restored = BoardEdits.Restore( deleted, Kinds ).Value;

        Assert.Equal( [BoardId.Overlay, BoardId.Whiteboard, BoardId.Blackboard], restored.Document.Boards.Select( board => board.Id ) );
        Assert.Equal( session.Document.ActiveScene, restored.Document.ActiveScene );
        Assert.Single( restored.Histories[page.Id].Undo );
        Assert.Equal( new Vector2( 40, 0 ), restored.PageOffsets[page.Id] );
        Assert.Empty( restored.Document.DeletedBoards );
        Assert.Empty( DocumentValidator.ValidateSession( restored, Kinds ) );
        Assert.Equal( EditRefusal.NoDeletedBoard, BoardEdits.Restore( restored, Kinds )
            .Refusal );
    }

    /// <summary>A missing built-in board does not come back once the boards are at the limit a new board meets.</summary>
    [Fact]
    public void AMissingBuiltInBoardDoesNotComeBackAtTheBoardLimit( )
    {
        var session = BoardEdits.Delete( Session.Create( ), BoardId.Whiteboard, DateTimeOffset.UnixEpoch ).Value;

        while ( session.Document.Boards.Length < BoardEdits.DefaultLimit )
        {
            session = BoardEdits.Create( session, BoardTemplates.Blackboard ).Value;
        }

        Assert.Equal( EditRefusal.BoardLimit, BoardEdits.WithBuiltIn( session, BoardId.Whiteboard )
            .Refusal );
    }

    /// <summary>A board that stood first comes back first.</summary>
    [Fact]
    public void ABoardThatStoodFirstComesBackFirst( )
    {
        var session = BoardEdits.Reorder( Session.Create( ), BoardId.Whiteboard, -1 ).Value;

        session = BoardEdits.Delete( session, BoardId.Whiteboard, DateTimeOffset.UnixEpoch ).Value;

        var restored = BoardEdits.Restore( session, Kinds ).Value;

        Assert.Equal( BoardId.Whiteboard, restored.Document.Boards[0].Id );
    }

    /// <summary>The bin keeps five boards; the oldest goes for good, with its pages, their histories and offsets.</summary>
    [Fact]
    public void TheBinKeepsFiveBoards( )
    {
        var session = Session.Create( );
        var first = default( SceneId );
        for ( var index = 0; index <= BoardEdits.DeletedLimit; index++ )
        {
            var id = BoardEdits.NewId( session.Document );
            session = BoardEdits.Switch( BoardEdits.Create( session, BoardTemplates.Whiteboard )
                    .Value, id ).Value;

            first = index == 0 ? session.Document.ActiveScene : first;
            session = session with { PageOffsets = session.PageOffsets.SetItem( session.Document.ActiveScene, new( 1, 1 ) ) };
            session = BoardEdits.Delete( session, id, DateTimeOffset.UnixEpoch ).Value;
        }

        Assert.Equal( BoardEdits.DeletedLimit, session.Document.DeletedBoards.Length );
        Assert.False( session.Histories.ContainsKey( first ) );
        Assert.False( session.PageOffsets.ContainsKey( first ) );
        Assert.Empty( DocumentValidator.ValidateSession( session, Kinds ) );
    }

    /// <summary>A board restored while its id is taken comes back under another, with its pages and their histories.</summary>
    [Fact]
    public void ARestoredBoardWhoseIdIsTakenComesBackUnderAnother( )
    {
        var session = BoardEdits.Switch( Session.Create( ), BoardId.Whiteboard ).Value;

        var page = session.Document.Active;
        session = HistoryEdits.Commit( session, page.Id, page with { Shapes = [DocumentContractTests.Box( )] }, "Draw", Kinds ).Value;

        session = BoardEdits.Delete( session, BoardId.Whiteboard, DateTimeOffset.UnixEpoch ).Value;

        session = BoardEdits.WithBuiltIn( session, BoardId.Whiteboard ).Value;

        var restored = BoardEdits.Restore( session, Kinds ).Value;

        Assert.Equal( "whiteboard-2", restored.Document.ActiveBoard.Id.Value );
        Assert.Equal( restored.Document.ActiveBoard.Id, Assert.Single( restored.Histories[page.Id].Undo )
            .After.Board );

        Assert.Empty( DocumentValidator.ValidateSession( restored, Kinds ) );
    }

    /// <summary>
    /// A moved page goes to the end of its new board's pages with its history and offset; the shown page stays shown there, and its old board
    /// goes on with its next page.
    /// </summary>
    [Fact]
    public void AMovedPageTakesItsHistoryAndOffsetAndStaysShown( )
    {
        var session = BoardEdits.Switch( Session.Create( ), BoardId.Blackboard ).Value;

        var stays = session.Document.ActiveScene;
        session = DocumentEdits.Create( session ).Value;

        var page = session.Document.Active;
        session = HistoryEdits.Commit( session, page.Id, page with { Shapes = [DocumentContractTests.Box( )] }, "Draw", Kinds ).Value;

        session = session with { PageOffsets = session.PageOffsets.Add( page.Id, new( 7, 7 ) ) };

        var moved = BoardEdits.MovePage( session, page.Id, BoardId.Whiteboard ).Value;

        Assert.Equal( (page.Id, BoardId.Whiteboard), (moved.Document.ActiveScene, moved.Document.Active.Board) );
        Assert.Equal( page.Id, moved.Document.FindBoard( BoardId.Whiteboard )!.ActivePage );
        Assert.Equal( stays, moved.Document.FindBoard( BoardId.Blackboard )!.ActivePage );
        Assert.All( moved.Histories[page.Id].Undo, step => Assert.Equal( BoardId.Whiteboard, step.After.Board ) );
        Assert.Equal( new Vector2( 7, 7 ), moved.PageOffsets[page.Id] );
        Assert.Empty( DocumentValidator.ValidateSession( moved, Kinds ) );
        Assert.Equal( EditRefusal.NoChange, BoardEdits.MovePage( moved, page.Id, BoardId.Whiteboard )
            .Refusal );
    }

    /// <summary>The live desktop's only page moved away leaves an empty page in its place; a picture does not move over the desktop.</summary>
    [Fact]
    public void MovingAwayTheLiveDesktopsPageLeavesAnEmptyOneAndPicturesStayOff( )
    {
        var asset = new AssetInfo( new( new string( 'a', 64 ) ), "image/png", 10, 10, 100 );
        var session = Session.Create( );
        var desktop = session.Document.ActiveScene;

        var moved = BoardEdits.MovePage( session, desktop, BoardId.Whiteboard ).Value;

        var fresh = Assert.Single( moved.Document.PagesOf( BoardId.Overlay ) );
        Assert.NotEqual( desktop, fresh.Id );
        Assert.Equal( fresh.Id, moved.Document.FindBoard( BoardId.Overlay )!.ActivePage );
        Assert.Empty( DocumentValidator.ValidateSession( moved, Kinds ) );

        var withPicture = ImageSceneEdits.Import( moved, asset, "Picture", Kinds ).Value;

        var picture = withPicture.Document.ActiveScene;
        Assert.Equal( EditRefusal.InvalidValue, BoardEdits.MovePage( withPicture, picture, BoardId.Overlay )
            .Refusal );

        Assert.Equal( EditRefusal.InvalidValue, BoardEdits.CopyPage( withPicture, picture, BoardId.Overlay, Kinds )
            .Refusal );
    }

    /// <summary>At the page limit, the live desktop's only page does not move away, since an empty one would take its place.</summary>
    [Fact]
    public void TheLiveDesktopsOnlyPageDoesNotMoveAwayAtThePageLimit( )
    {
        var session = BoardEdits.Switch( Session.Create( ), BoardId.Whiteboard ).Value;

        while ( !DocumentEdits.Full( session.Document ) )
        {
            session = DocumentEdits.Create( session ).Value;
        }

        var desktop = Assert.Single( session.Document.PagesOf( BoardId.Overlay ) );

        Assert.Equal( EditRefusal.SceneLimit, BoardEdits.MovePage( session, desktop.Id, BoardId.Whiteboard )
            .Refusal );
    }
}
