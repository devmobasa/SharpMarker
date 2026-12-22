using System.Collections.Immutable;

namespace SharpMarker.Domain;

/// <summary>Moving and copying a page to another board.</summary>
public static partial class BoardEdits
{
    /// <summary>
    /// Moves a page to the end of another board's pages, with every snapshot of its history and where it was moved to. Its old board goes on
    /// with the next page, else the one before; the live desktop's board, left without one, gets an empty page. A shown page stays shown, on
    /// its new board; a board that had no pages opens on it. A picture, now or anywhere in its history, does not go over the live desktop.
    /// </summary>
    public static EditResult<Session> MovePage( Session session, SceneId id, BoardId target )
    {
        var document = session.Document;
        var page = document.Scenes.FirstOrDefault( scene => scene.Id == id );
        if ( page is null || document.FindBoard( target ) is null )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        if ( page.Board == target )
        {
            return new( session, EditRefusal.NoChange );
        }

        if ( target == BoardId.Overlay && !DocumentEdits.MayStandOnOverlay( session, page ) )
        {
            return new( session, EditRefusal.InvalidValue );
        }

        var heir = DocumentEdits.Heir( document, page );
        var replaced = heir is null && page.Board == BoardId.Overlay;
        if ( replaced && DocumentEdits.Full( document ) )
        {
            return new( session, EditRefusal.SceneLimit );
        }

        var histories = session.Histories;
        var scenes = document.Scenes.Remove( page );
        if ( replaced )
        {
            heir = Scene.Create( DocumentEdits.NewPageName( document with { Scenes = scenes }, BoardId.Overlay ) );
            scenes = scenes.Insert( document.Scenes.IndexOf( page ), heir );
            histories = histories.Add( heir.Id, SceneHistory.Empty );
        }

        Scene Rehome( Scene snapshot ) => snapshot with { Board = target };

        var moved = Rehome( page );
        if ( histories.TryGetValue( id, out var history ) )
        {
            histories = histories.SetItem( id, DocumentEdits.Rewrite( history, Rehome ) );
        }

        var last = scenes.LastOrDefault( scene => scene.Board == target );
        scenes = scenes.Insert( last is null ? scenes.Length : scenes.IndexOf( last ) + 1, moved );
        var boards = document.Boards.Select( board =>
            board.Id == page.Board && board.ActivePage == id ? board with { ActivePage = heir?.Id } :
            board.Id == target && board.ActivePage is null ? board with { ActivePage = id } : board );

        var result = document with { Boards = [.. boards], Scenes = scenes };

        return new( session with { Document = document.ActiveScene == id ? result.Activate( id ) : result, Histories = histories } );
    }

    /// <summary>
    /// Copies a page to the end of another board's pages: new ids, an empty history and where the original was moved to. The shown page stays
    /// shown; a board that had no pages opens on the copy. A picture does not go over the live desktop.
    /// </summary>
    public static EditResult<Session> CopyPage( Session session, SceneId id, BoardId target, ShapeKindRegistry kinds )
    {
        var document = session.Document;
        var page = document.Scenes.FirstOrDefault( scene => scene.Id == id );
        if ( page is null || document.FindBoard( target ) is null )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        if ( DocumentEdits.Full( document ) )
        {
            return new( session, EditRefusal.SceneLimit );
        }

        if ( target == BoardId.Overlay && !DocumentEdits.Overlaid( page.Background ) )
        {
            return new( session, EditRefusal.InvalidValue );
        }

        var copy = page with
        {
            Id = SceneId.New( ),
            Board = target,
            Name = DocumentEdits.CopyName( document, page, target ),
            Shapes = SceneEdits.ClonePage( page.Shapes )
        };

        var last = document.Scenes.LastOrDefault( scene => scene.Board == target );
        var boards = document.Boards.Select( board => board.Id == target && board.ActivePage is null ? board with { ActivePage = copy.Id } : board );
        var offsets = session.PageOffsets.TryGetValue( id, out var offset ) ? session.PageOffsets.Add( copy.Id, offset ) : session.PageOffsets;
        var candidate = session with
        {
            Document = document with
            {
                Boards = [.. boards],
                Scenes = document.Scenes.Insert( last is null ? document.Scenes.Length : document.Scenes.IndexOf( last ) + 1, copy )
            },
            Histories = session.Histories.Add( copy.Id, SceneHistory.Empty ),
            PageOffsets = offsets
        };

        return ImageSceneEdits.WithinBudget( candidate, kinds ) ? new( candidate ) : new( session, EditRefusal.AssetBudget );
    }
}
