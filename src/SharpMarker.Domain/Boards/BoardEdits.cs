namespace SharpMarker.Domain;

/// <summary>Board edits. They change the boards themselves, not a page's drawing, so they are not part of any page's undo.</summary>
public static partial class BoardEdits
{
    /// <summary>The most live boards a session holds unless configured otherwise; a new board and a restored one are refused beyond it.</summary>
    public const int DefaultLimit = 24;

    /// <summary>
    /// Shows a board at its active page. A board without pages gets its first one, unless the document is full, in which case nothing
    /// changes.
    /// </summary>
    public static EditResult<Session> Switch( Session session, BoardId id )
    {
        var board = session.Document.FindBoard( id );
        if ( board is null )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        if ( board.ActivePage is { } page )
        {
            return page == session.Document.ActiveScene
                ? new( session, EditRefusal.NoChange )
                : new( session with { Document = session.Document.Activate( page ) } );
        }

        return DocumentEdits.Create( session, id );
    }

    /// <summary>
    /// The session with a built-in board added at the end, with no pages, when it has none by that id; refused at <paramref name="limit"/>
    /// boards, as a new board is. A deleted board that holds the id keeps its pages, those of its put in the bin before it, and their histories
    /// under an id of its own, so it and they can still be restored to it.
    /// </summary>
    public static EditResult<Session> WithBuiltIn( Session session, BoardId id, int limit = DefaultLimit )
    {
        var document = session.Document;
        if ( document.FindBoard( id ) is not null )
        {
            return new( session );
        }

        if ( document.Boards.Length >= Math.Min( limit, DocumentValidator.BoardLimit ) )
        {
            return new( session, EditRefusal.BoardLimit );
        }

        var builtIn = BoardTemplates.BuiltIns.Single( item => item.Id == id );
        var holder = document.DeletedBoards.FirstOrDefault( deleted => deleted.Board.Id == id );
        if ( holder is null )
        {
            return new( session with { Document = document with { Boards = document.Boards.Add( builtIn ) } } );
        }

        var moved = FreeId( document, id );

        Scene Rehome( Scene page ) => page with { Board = moved };

        var binned = document
            .DeletedScenes.Where( deleted => deleted.Scene.Board == id )
            .ToArray( );

        var histories = session.Histories;
        foreach ( var page in holder
                     .Pages.Concat( binned.Select( deleted => deleted.Scene ) )
                     .Where( page => histories.ContainsKey( page.Id ) ) )
        {
            histories = histories.SetItem( page.Id, DocumentEdits.Rewrite( histories[page.Id], Rehome ) );
        }

        var renamed = holder with { Board = holder.Board with { Id = moved }, Pages = [.. holder.Pages.Select( Rehome )] };

        return new( session with
        {
            Document = document with
            {
                Boards = document.Boards.Add( builtIn ),
                DeletedScenes =
                [
                    .. document.DeletedScenes.Select( deleted => !binned.Contains( deleted ) ? deleted : deleted with { Scene = Rehome( deleted.Scene ) } )
                ],
                DeletedBoards = document.DeletedBoards.Replace( holder, renamed )
            },
            Histories = histories
        } );
    }

    /// <summary>The first id after <paramref name="id"/> that no live or deleted board has: "whiteboard-2", "whiteboard-3" and on.</summary>
    public static BoardId FreeId( Document document, BoardId id )
    {
        var taken = Taken( document );
        var stem = id
            .Value[..Math.Min( id.Value.Length, BoardId.MaxLength - 4 )]
            .TrimEnd( '-' );

        var number = 2;
        while ( taken.Contains( new( stem + "-" + number ) ) )
        {
            number++;
        }

        return new( stem + "-" + number );
    }
}
