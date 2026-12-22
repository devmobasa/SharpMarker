using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

/// <summary>Undo, redo and commits cost the page they change, however long the session's history is.</summary>
public sealed class HistoryScaleTests
{
    private const int Shapes = 2_000;

    [Fact]
    public void UndoAndRedoLookOnlyAtThePageTheyReplay( )
    {
        var counting = new CountingKinds( );
        var session = LargeSessions.Build( counting.Registry, pages: 4, shapes: Shapes, steps: 50, images: true );
        var page = session.Document.Scenes[0].Id;

        counting.Reset( );
        var undone = HistoryEdits.Undo( session, page, counting.Registry );
        Assert.True( undone.Success, undone.Refusal.ToString( ) );
        var redone = HistoryEdits.Redo( undone.Value, page, counting.Registry );
        Assert.True( redone.Success, redone.Refusal.ToString( ) );

        Assert.Equal( 0, counting.Inspections );
        Assert.True( counting.AssetLookups <= 3 * (Shapes + 60), $"{counting.AssetLookups} image lookups for one page" );
    }

    [Fact]
    public void UndoAllLooksAtEachReplayedStepOnce( )
    {
        var counting = new CountingKinds( );
        var session = LargeSessions.Build( counting.Registry, pages: 4, shapes: Shapes, steps: 50, images: true );
        var page = session.Document.Scenes[0].Id;

        counting.Reset( );
        var undone = HistoryEdits.UndoAll( session, page, counting.Registry );

        Assert.True( undone.Success, undone.Refusal.ToString( ) );
        Assert.Empty( undone.Value.Histories[page].Undo );
        Assert.Equal( 0, counting.Inspections );
        Assert.True( counting.AssetLookups <= 52 * (Shapes + 60), $"{counting.AssetLookups} image lookups for 51 steps" );
    }

    [Theory]
    [InlineData( "add", 1 )]
    [InlineData( "change", 1 )]
    [InlineData( "remove", 0 )]
    [InlineData( "background", 0 )]
    public void ACommitInspectsOnlyTheShapesItAddsOrChanges( string edit, int inspections )
    {
        var counting = new CountingKinds( );
        var (session, picture) = LargeSessions
            .Build( counting.Registry, pages: 2, shapes: Shapes, steps: 3 )
            .WithPicture( );

        var page = session.Document.Scenes[0];

        counting.Reset( );
        var committed = edit == "background"
            ? DocumentEdits.SetBackground( session, page.Id, picture, counting.Registry )
            : HistoryEdits.Commit( session, page.Id, Edited( page, edit ), "Edit", counting.Registry );

        Assert.True( committed.Success, committed.Refusal.ToString( ) );
        Assert.Equal( inspections, counting.Inspections );
    }

    [Theory]
    [InlineData( "restore page", 0 )]
    [InlineData( "restore board", 0 )]
    [InlineData( "copy page", 1 )]
    public void RestoringAndCopyingReadNoPageThatWasReadBefore( string edit, int newPages )
    {
        var warm = new CountingKinds( );
        var cold = new CountingKinds( );
        var session = LargeSessions.Build( warm.Registry, pages: 3, shapes: Shapes, steps: 20, images: true );
        var deleted = edit switch
        {
            "restore page" => DocumentEdits.Delete( session, session.Document.Scenes[0].Id, DateTimeOffset.UnixEpoch ).Value,
            "restore board" => BoardEdits.Delete( session, BoardId.Whiteboard, DateTimeOffset.UnixEpoch ).Value,
            _ => session
        };

        Assert.True( ImageSceneEdits.WithinBudget( session, warm.Registry ) );

        warm.Reset( );
        var edited = RestoredOrCopied( deleted, edit, warm.Registry );
        var first = RestoredOrCopied( deleted, edit, cold.Registry );

        Assert.True( edited.Success, edited.Refusal.ToString( ) );
        Assert.True( first.Success, first.Refusal.ToString( ) );
        Assert.True( cold.AssetLookups > 60 * Shapes, $"{cold.AssetLookups} image lookups by a registry that knew no page" );
        Assert.True( warm.AssetLookups <= newPages * (Shapes + 60), $"{warm.AssetLookups} image lookups for {newPages} new pages" );
    }

    private static EditResult<Session> RestoredOrCopied( Session session, string edit, ShapeKindRegistry kinds ) => edit switch
    {
        "restore page" => DocumentEdits.Restore( session, kinds ),
        "restore board" => BoardEdits.Restore( session, kinds ),
        _ => BoardEdits.CopyPage( session, session.Document.Scenes[0].Id, BoardId.Blackboard, kinds )
    };

    [Fact]
    public void ACommitStillRefusesAnInvalidShapeAmongTheHeldOnes( )
    {
        var kinds = new CountingKinds( ).Registry;
        var session = LargeSessions.Build( kinds, pages: 1, shapes: 100, steps: 1 );
        var page = session.Document.Scenes[0];
        var invalid = LargeSessions.Stroke( 7_000 ) with { Points = [new( 2e9f, 0 ), new( 1, 1 )] };

        var committed = HistoryEdits.Commit( session, page.Id, page with { Shapes = page.Shapes.Insert( 50, invalid ) }, "Edit", kinds );

        Assert.Equal( EditRefusal.InvalidValue, committed.Refusal );
    }

    private static Scene Edited( Scene page, string edit ) => edit switch
    {
        "add" => page with { Shapes = page.Shapes.Add( LargeSessions.Stroke( 9_000 ) ) },
        "change" => page with { Shapes = page.Shapes.SetItem( 10, page.Shapes[10] with { Placement = new( new( 5, 5 ), 0 ) } ) },
        _ => page with { Shapes = page.Shapes.RemoveAt( 10 ) }
    };
}
