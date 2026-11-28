using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed partial class BoardManagementTests
{
    /// <summary>A copy gets new ids, an empty history and the original's offset, at the end of its board; the shown page stays shown.</summary>
    [Fact]
    public void ACopyHasNewIdsAnEmptyHistoryAndTheOriginalsOffset( )
    {
        var session = Session.Create( );
        var page = session.Document.Active;
        var shape = DocumentContractTests.Box( );
        session = HistoryEdits.Commit( session, page.Id, page with { Shapes = [shape] }, "Draw", Kinds ).Value;

        session = session with { PageOffsets = session.PageOffsets.Add( page.Id, new( 3, 4 ) ) };

        var copied = BoardEdits.CopyPage( session, page.Id, BoardId.Blackboard ).Value;

        var copy = Assert.Single( copied.Document.PagesOf( BoardId.Blackboard ) );
        Assert.Equal( (page.Id, "Page 1"), (copied.Document.ActiveScene, copy.Name) );
        Assert.NotEqual( page.Id, copy.Id );
        Assert.NotEqual( shape.Id, Assert.Single( copy.Shapes )
            .Id );

        Assert.Empty( copied.Histories[copy.Id].Undo );
        Assert.Equal( new Vector2( 3, 4 ), copied.PageOffsets[copy.Id] );
        Assert.Equal( copy.Id, copied.Document.FindBoard( BoardId.Blackboard )!.ActivePage );
        Assert.Empty( DocumentValidator.ValidateSession( copied, Kinds ) );
        Assert.Equal( "Page 1 copy", BoardEdits
            .CopyPage( copied, page.Id, BoardId.Blackboard )
            .Value.Document.PagesOf( BoardId.Blackboard )
            .Last( )
            .Name );
    }

    /// <summary>A page that keeps a colour from before boards goes back to its board's look, as an edit that can be undone.</summary>
    [Fact]
    public void UsingTheBoardsAppearanceClearsAnOverrideAsAnUndoableEdit( )
    {
        var session = Session.Create( );
        var page = session.Document.ActiveScene;
        var coloured = DocumentEdits.SetBackground( session, page, new BoardBackground( new( 9, 9, 9 ) ), Kinds ).Value;

        var cleared = DocumentEdits.UseBoardLook( coloured, page, Kinds ).Value;

        Assert.IsType<InheritBackground>( cleared.Document.Active.Background );
        Assert.Equal( "Use board appearance", cleared
            .Histories[page]
            .Undo[^1].Label );

        Assert.Equal( EditRefusal.NoChange, DocumentEdits.UseBoardLook( cleared, page, Kinds )
            .Refusal );
    }

    /// <summary>
    /// The editor keeps a board's name, look, pen, pin and saving at once and leaves the page it opens on; the live desktop's look stays,
    /// a name must be 1 to 64 characters, and paper must be valid.
    /// </summary>
    [Fact]
    public void TheEditorKeepsABoardsLookPenPinAndNameAtOnce( )
    {
        var session = BoardEdits.Switch( Session.Create( ), BoardId.Whiteboard ).Value;

        var board = session.Document.FindBoard( BoardId.Whiteboard )!;
        var edited = board with
        {
            Name = " Maths ",
            Look = BoardLook.Solid( BoardColors.Slate ) with { Paper = new( PaperKind.Grid, 24 ) },
            Pen = BoardPen.Keep,
            Pinned = true,
            ActivePage = null
        };

        var kept = BoardEdits
            .Edit( session, edited )
            .Value.Document.FindBoard( BoardId.Whiteboard )!;

        Assert.Equal( edited with { Name = "Maths", ActivePage = board.ActivePage }, kept );
        Assert.Equal( EditRefusal.NoChange, BoardEdits.Edit( session, board )
            .Refusal );

        Assert.Equal( EditRefusal.InvalidName, BoardEdits.Edit( session, board with { Name = "  " } )
            .Refusal );

        var tooFine = board with { Look = board.Look with { Paper = new( PaperKind.Dots, 4 ) } };
        Assert.Equal( EditRefusal.InvalidValue, BoardEdits.Edit( session, tooFine )
            .Refusal );

        var overlay = session.Document.FindBoard( BoardId.Overlay )!;
        Assert.Equal( EditRefusal.InvalidValue, BoardEdits.Edit( session, overlay with { Look = BoardLook.Solid( BoardColors.Cream ) } )
            .Refusal );

        Assert.Equal( "Desk", BoardEdits
            .Edit( session, overlay with { Name = "Desk" } )
            .Value.Document.FindBoard( BoardId.Overlay )!.Name );
    }
}
