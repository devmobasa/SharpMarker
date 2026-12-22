using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed class DuplicateBoardTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    [Fact]
    public void CopiesKeepBoardAndPageValuesWithIndependentIdsAndHistories( )
    {
        var session = BoardEdits.Switch( Session.Create( ), BoardId.Whiteboard ).Value;

        var source = session.Document.ActiveBoard with
        {
            Name = "Teaching",
            Look = new( new( 20, 40, 60 ), new( PaperKind.Dots, 32 ) ),
            Pen = new( new( 200, 100, 30 ), false ),
            Pinned = true,
            Persist = false
        };

        session = BoardEdits.Edit( session, source ).Value;

        var first = session.Document.ActiveScene;
        var group = GroupId.New( );
        var box = DocumentContractTests.Box( ) with { Group = group, Locked = true };
        session = HistoryEdits.Commit( session, first,
                session.Document.Active with { Shapes = [box, box with { Id = ShapeId.New( ) }], NextCallout = 7, NextArrowLabel = 9 }, "Draw", Kinds ).Value;

        session = DocumentEdits.Create( session ).Value;

        session = DocumentEdits.Rename( session, session.Document.ActiveScene, "Page 1" ).Value;

        session = session with { Document = session.Document.Activate( first ), PageOffsets = session.PageOffsets.Add( first, new( 20, 30 ) ) };
        var result = BoardEdits.Duplicate( session, source.Id, Kinds );
        Assert.True( result.Success );
        var copied = result.Value;
        var board = copied.Document.ActiveBoard;
        Assert.Equal( 2, copied.Document.Boards.IndexOf( board ) );
        Assert.Equal( "Teaching (copy)", board.Name );
        Assert.Equal( (source.Look, source.Pen, source.Pinned, source.Persist), (board.Look, board.Pen, board.Pinned, board.Persist) );
        Assert.Equal( ["Page 1", "Page 1"], copied
            .Document.PagesOf( board.Id )
            .Select( page => page.Name ) );

        var page = copied.Document.Active;
        Assert.NotEqual( first, page.Id );
        Assert.Equal( (7, 9), (page.NextCallout, page.NextArrowLabel) );
        Assert.Equal( new Vector2( 20, 30 ), copied.PageOffsets[page.Id] );
        Assert.DoesNotContain( page.Shapes, shape => session.Document.Active.Shapes.Any( original => original.Id == shape.Id ) );
        Assert.All( page.Shapes, shape => Assert.True( shape.Locked ) );
        Assert.Single( page
            .Shapes.Select( shape => shape.Group )
            .Distinct( ) );

        Assert.DoesNotContain( page.Shapes, shape => shape.Group == group );
        Assert.All( copied.Document.PagesOf( board.Id ), item => Assert.Equal( SceneHistory.Empty, copied.Histories[item.Id] ) );
        Assert.Equal( session.Histories[first], copied.Histories[first] );
        Assert.Empty( DocumentValidator.ValidateSession( copied, Kinds ) );
    }

    [Theory]
    [InlineData( 98, true )]
    [InlineData( 99, false )]
    [InlineData( 100, false )]
    public void ThePageLimitAdmitsTheWholeCopyOrChangesNothing( int pages, bool success )
    {
        var session = BoardEdits.Switch( Session.Create( ), BoardId.Whiteboard ).Value;

        session = DocumentEdits.Create( session ).Value;

        session = BoardEdits.Switch( session, BoardId.Blackboard ).Value;

        while ( session.Document.Scenes.Length - 1 < pages )
        {
            session = DocumentEdits.Create( session ).Value;
        }

        var result = BoardEdits.Duplicate( session, BoardId.Whiteboard, Kinds );
        Assert.Equal( success, result.Success );
        if ( success )
        {
            Assert.Equal( 101, result.Value.Document.Scenes.Length );
            Assert.Equal( 2, result
                .Value.Document.PagesOf( result.Value.Document.ActiveBoard.Id )
                .Count( ) );

            Assert.Empty( DocumentValidator.ValidateSession( result.Value, Kinds ) );
        }
        else
        {
            Assert.Equal( EditRefusal.SceneLimit, result.Refusal );
            Assert.Same( session, result.Value );
        }
    }

    [Theory]
    [InlineData( "missing", 24, EditRefusal.MissingTarget )]
    [InlineData( "overlay", 24, EditRefusal.InvalidValue )]
    [InlineData( "whiteboard", 3, EditRefusal.BoardLimit )]
    public void RefusalsRetainTheOriginalSession( string id, int limit, EditRefusal refusal )
    {
        var session = Session.Create( );
        var result = BoardEdits.Duplicate( session, new( id ), Kinds, limit );
        Assert.Equal( refusal, result.Refusal );
        Assert.Same( session, result.Value );
    }

    [Fact]
    public void EmptyBoardsOpenAFirstPageAndRepeatedCopiesHaveUniqueIds( )
    {
        var session = Session.Create( );
        var first = BoardEdits.Duplicate( session, BoardId.Blackboard, Kinds ).Value;

        var second = BoardEdits.Duplicate( first, BoardId.Blackboard, Kinds ).Value;

        Assert.Equal( "Blackboard (copy)", second.Document.ActiveBoard.Name );
        Assert.NotEqual( first.Document.ActiveBoard.Id, second.Document.ActiveBoard.Id );
        Assert.Single( second.Document.PagesOf( second.Document.ActiveBoard.Id ) );
        Assert.Null( second.Document.FindBoard( BoardId.Blackboard )!.ActivePage );
        Assert.Empty( DocumentValidator.ValidateSession( second, Kinds ) );
    }

    [Fact]
    public void LongBoardNamesKeepTheCopySuffixAndWholeUnicodeCharacters( )
    {
        var session = Session.Create( );
        session = BoardEdits.Rename( session, BoardId.Whiteboard, new string( 'x', 56 ) + "😀yyyyyy" ).Value;

        var copied = BoardEdits.Duplicate( session, BoardId.Whiteboard, Kinds ).Value;

        Assert.Equal( new string( 'x', 56 ) + " (copy)", copied.Document.ActiveBoard.Name );
        Assert.Empty( DocumentValidator.ValidateSession( copied, Kinds ) );
    }
}
