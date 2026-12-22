using System.Collections.Immutable;

namespace SharpMarker.Domain;

/// <summary>Deleting a board with its pages, and bringing it back.</summary>
public static partial class BoardEdits
{
    /// <summary>The most deleted boards kept to restore; the oldest goes for good, with its pages, their histories and offsets.</summary>
    public const int DeletedLimit = 5;

    /// <summary>
    /// Puts a board in the bin with its pages in order; their histories and offsets stay. The live desktop's board cannot be deleted, and is
    /// shown when the shown board goes.
    /// </summary>
    public static EditResult<Session> Delete( Session session, BoardId id, DateTimeOffset deletedUtc )
    {
        var document = session.Document;
        var board = document.FindBoard( id );
        if ( board is null )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        if ( id == BoardId.Overlay )
        {
            return new( session, EditRefusal.InvalidValue );
        }

        var pages = document
            .PagesOf( id )
            .ToImmutableArray( );

        var bin = document.DeletedBoards.Add( new( board, document.Boards.IndexOf( board ), pages, deletedUtc ) );
        var histories = session.Histories;
        var offsets = session.PageOffsets;
        var binned = document.DeletedScenes;
        if ( bin.Length > DeletedLimit )
        {
            // A board that does not save its pages takes those of its in the bin with it, as nothing would leave them out when saved.
            var gone = bin[0];
            binned = gone.Board.Persist ? binned : binned.RemoveAll( deleted => deleted.Scene.Board == gone.Board.Id );
            var evicted = gone
                .Pages.Concat( document
                    .DeletedScenes.Except( binned )
                    .Select( deleted => deleted.Scene ) )
                .Select( page => page.Id )
                .ToArray( );

            histories = histories.RemoveRange( evicted );
            offsets = offsets.RemoveRange( evicted );
            bin = bin.RemoveAt( 0 );
        }

        var result = document with
        {
            Boards = document.Boards.Remove( board ),
            Scenes = document.Scenes.RemoveAll( page => page.Board == id ),
            DeletedScenes = binned,
            DeletedBoards = bin
        };

        if ( document.ActiveBoard.Id == id )
        {
            result = result.Activate( result.FindBoard( BoardId.Overlay )!.ActivePage!.Value );
        }

        return new( session with { Document = result, Histories = histories, PageOffsets = offsets } );
    }

    /// <summary>
    /// Brings back the newest deleted board where it stood, with its pages after every other page, and shows it when it has pages. An id
    /// taken in the meantime gets a suffix. Refused at <paramref name="limit"/> boards or when its pages would pass the page limit.
    /// </summary>
    public static EditResult<Session> Restore( Session session, ShapeKindRegistry kinds, int limit = DefaultLimit )
    {
        var document = session.Document;
        if ( document.DeletedBoards.IsEmpty )
        {
            return new( session, EditRefusal.NoDeletedBoard );
        }

        var deleted = document.DeletedBoards[^1];
        if ( document.Boards.Length >= Math.Min( limit, DocumentValidator.BoardLimit ) )
        {
            return new( session, EditRefusal.BoardLimit );
        }

        if ( document.Scenes.Length - 1 + deleted.Pages.Length > DocumentEdits.SceneLimit )
        {
            return new( session, EditRefusal.SceneLimit );
        }

        var remaining = document with { DeletedBoards = document.DeletedBoards.RemoveAt( document.DeletedBoards.Length - 1 ) };
        var id = remaining.FindBoard( deleted.Board.Id ) is null ? deleted.Board.Id : FreeId( remaining, deleted.Board.Id );
        var histories = session.Histories;
        var pages = deleted.Pages;
        if ( id != deleted.Board.Id )
        {
            Scene Rehome( Scene page ) => page with { Board = id };

            pages = [.. pages.Select( Rehome )];
            foreach ( var page in pages.Where( page => histories.ContainsKey( page.Id ) ) )
            {
                histories = histories.SetItem( page.Id, DocumentEdits.Rewrite( histories[page.Id], Rehome ) );
            }
        }

        var board = deleted.Board with { Id = id };
        var restored = remaining with
        {
            Boards = remaining.Boards.Insert( Math.Clamp( deleted.OriginalIndex, 0, remaining.Boards.Length ), board ),
            Scenes = remaining.Scenes.AddRange( pages )
        };

        var candidate = session with { Document = board.ActivePage is { } opened ? restored.Activate( opened ) : restored, Histories = histories };

        return ImageSceneEdits.WithinBudget( candidate, kinds ) ? new( candidate ) : new( session, EditRefusal.AssetBudget );
    }
}
