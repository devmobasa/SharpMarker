using System.Collections.Immutable;
using System.Numerics;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

/// <summary>A board that keeps its pages to itself is written without them, and the session in memory keeps them.</summary>
public sealed class BoardSavingTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    [Fact]
    public void ABoardThatKeepsItsPagesToItselfIsWrittenWithoutThem( )
    {
        var session = OnWhiteboard( out var first, out var second );
        session = Unsaved( session, BoardId.Whiteboard );
        session = DocumentEdits.Delete( session, second, DateTimeOffset.UnixEpoch ).Value;

        var saved = BoardEdits.Saved( session );

        Assert.Empty( saved.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.Null( saved.Document.FindBoard( BoardId.Whiteboard )!.ActivePage );
        Assert.Equal( saved.Document.FindBoard( BoardId.Overlay )!.ActivePage, saved.Document.ActiveScene );
        Assert.False( saved.Histories.ContainsKey( first ) );
        Assert.False( saved.PageOffsets.ContainsKey( first ) );
        Assert.DoesNotContain( saved.Document.DeletedScenes, deleted => deleted.Scene.Id == second );
        Assert.Empty( DocumentValidator.ValidateSession( saved, Kinds ) );
        Assert.Equal( first, session.Document.ActiveScene );
        Assert.Contains( session.Document.Scenes, page => page.Id == first );
    }

    /// <summary>The live desktop's board, written so, keeps one empty page, which a page shown there becomes.</summary>
    [Fact]
    public void TheLiveDesktopsBoardWrittenSoKeepsOneEmptyPage( )
    {
        var session = Session.Create( );
        var page = session.Document.ActiveScene;
        session = HistoryEdits.Commit( session, page, session.Document.Active with { Shapes = [Stroke( )] }, "Draw", Kinds ).Value;

        session = Unsaved( session, BoardId.Overlay );

        var saved = BoardEdits.Saved( session );

        var blank = Assert.Single( saved.Document.PagesOf( BoardId.Overlay ) );
        Assert.Empty( blank.Shapes );
        Assert.NotEqual( page, blank.Id );
        Assert.Equal( blank.Id, saved.Document.ActiveScene );
        Assert.Equal( blank.Id, saved.Document.FindBoard( BoardId.Overlay )!.ActivePage );
        Assert.Empty( DocumentValidator.ValidateSession( saved, Kinds ) );
    }

    [Fact]
    public void ADeletedBoardThatKeepsItsPagesToItselfIsWrittenEmpty( )
    {
        var session = Unsaved( OnWhiteboard( out _, out _ ), BoardId.Whiteboard );
        session = BoardEdits.Delete( session, BoardId.Whiteboard, DateTimeOffset.UnixEpoch ).Value;

        var deleted = Assert.Single( BoardEdits.Saved( session )
            .Document.DeletedBoards );

        Assert.Empty( deleted.Pages );
        Assert.Null( deleted.Board.ActivePage );
        Assert.Empty( DocumentValidator.ValidateSession( BoardEdits.Saved( session ), Kinds ) );
    }

    [Fact]
    public void ASessionWhoseBoardsAllSaveIsWrittenAsItIs( )
    {
        var session = OnWhiteboard( out _, out _ );

        Assert.Same( session, BoardEdits.Saved( session ) );
    }

    /// <summary>
    /// A deleted board's pages put in the bin before it go with it when its built-in id is taken again, so they are still left out when written
    /// rather than being saved as the new board's.
    /// </summary>
    [Fact]
    public void ABoardsBinnedPagesGoWithItWhenItsBuiltInIsMadeAgain( )
    {
        var session = Unsaved( OnWhiteboard( out _, out var second ), BoardId.Whiteboard );
        session = DocumentEdits.Delete( session, second, DateTimeOffset.UnixEpoch ).Value;

        session = BoardEdits.Delete( session, BoardId.Whiteboard, DateTimeOffset.UnixEpoch ).Value;

        session = BoardEdits.WithBuiltIn( session, BoardId.Whiteboard ).Value;

        var moved = Assert.Single( session.Document.DeletedBoards ).Board.Id;

        Assert.NotEqual( BoardId.Whiteboard, moved );
        Assert.Equal( moved, Assert.Single( session.Document.DeletedScenes )
            .Scene.Board );

        Assert.Empty( DocumentValidator.ValidateSession( session, Kinds ) );
        Assert.Empty( BoardEdits.Saved( session )
            .Document.DeletedScenes );
    }

    /// <summary>A deleted board that does not save its pages, gone for good from a full bin, takes its pages in the bin with it.</summary>
    [Fact]
    public void ABoardGoneFromTheBinTakesItsBinnedPagesWhenItDoesNotSaveThem( )
    {
        var session = Unsaved( OnWhiteboard( out _, out var second ), BoardId.Whiteboard );
        session = DocumentEdits.Delete( session, second, DateTimeOffset.UnixEpoch ).Value;

        session = BoardEdits.Delete( session, BoardId.Whiteboard, DateTimeOffset.UnixEpoch ).Value;

        for ( var made = 0; made < BoardEdits.DeletedLimit; made++ )
        {
            session = BoardEdits.Create( session, BoardTemplates.Whiteboard with { Name = "Board " + made } ).Value;

            var id = session.Document.Boards.Single( board => board.Name == "Board " + made ).Id;

            session = BoardEdits.Delete( session, id, DateTimeOffset.UnixEpoch ).Value;
        }

        Assert.DoesNotContain( session.Document.DeletedBoards, deleted => deleted.Board.Id == BoardId.Whiteboard );
        Assert.Empty( session.Document.DeletedScenes );
        Assert.False( session.Histories.ContainsKey( second ) );
        Assert.Empty( DocumentValidator.ValidateSession( session, Kinds ) );
    }

    /// <summary>Two drawn pages on the whiteboard, the first shown and moved, the second after it.</summary>
    private static Session OnWhiteboard( out SceneId first, out SceneId second )
    {
        var session = BoardEdits.Switch( Session.Create( ), BoardId.Whiteboard ).Value;

        first = session.Document.ActiveScene;
        session = HistoryEdits.Commit( session, first, session.Document.Active with { Shapes = [Stroke( )] }, "Draw", Kinds ).Value;

        session = DocumentEdits.Create( session ).Value;

        second = session.Document.ActiveScene;
        session = session with { Document = session.Document.Activate( first ), PageOffsets = session.PageOffsets.Add( first, new Vector2( 40, 20 ) ) };

        return session;
    }

    private static Session Unsaved( Session session, BoardId id ) => session with
    {
        Document = session.Document with
        {
            Boards = [.. session.Document.Boards.Select( board => board.Id == id ? board with { Persist = false } : board )]
        }
    };

    private static StrokeShape Stroke( ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 10, 10 ), 0 ),
        Style = new( new( 255, 0, 0 ), 4, null, 1, LineCap.Round, LineJoin.Round ),
        Points = ImmutableArray.Create( new Point2( 0, 0 ), new Point2( 20, 20 ) )
    };
}
