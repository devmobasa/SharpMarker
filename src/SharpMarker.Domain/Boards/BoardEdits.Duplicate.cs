namespace SharpMarker.Domain;

public static partial class BoardEdits
{
    /// <summary>
    /// Copies a board after itself and shows its remembered page. Page copies use the existing copy policy: fresh object/group ids,
    /// empty histories and retained page names, backdrops, counters and offsets. Any refusal leaves the original session intact.
    /// </summary>
    public static EditResult<Session> Duplicate( Session session, BoardId id, int limit = DefaultLimit )
    {
        var document = session.Document;
        if ( document.FindBoard( id ) is not { } source )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        if ( id == BoardId.Overlay )
        {
            return new( session, EditRefusal.InvalidValue );
        }

        if ( document.Boards.Length >= Math.Min( limit, DocumentValidator.BoardLimit ) )
        {
            return new( session, EditRefusal.BoardLimit );
        }

        var copy = source with { Id = NewId( document ), Name = CopiedBoardName( source.Name ), ActivePage = null };
        var candidate = session with { Document = document with { Boards = document.Boards.Insert( document.Boards.IndexOf( source ) + 1, copy ) } };
        SceneId? active = null;
        foreach ( var page in document.PagesOf( id ) )
        {
            var copied = CopyPage( candidate, page.Id, copy.Id );
            if ( !copied.Success )
            {
                return new( session, copied.Refusal );
            }

            candidate = copied.Value;
            var cloned = candidate
                .Document.PagesOf( copy.Id )
                .Last( );

            candidate = candidate with
            {
                Document = candidate.Document with { Scenes = candidate.Document.Scenes.Replace( cloned, cloned with { Name = page.Name } ) }
            };

            if ( source.ActivePage == page.Id )
            {
                active = cloned.Id;
            }
        }

        var added = candidate.Document.FindBoard( copy.Id )!;
        candidate = candidate with
        {
            Document = candidate.Document with { Boards = candidate.Document.Boards.Replace( added, added with { ActivePage = active } ) }
        };

        var shown = Switch( candidate, copy.Id );

        return shown.Success ? shown : new( session, shown.Refusal );
    }

    private static string CopiedBoardName( string name )
    {
        const string suffix = " (copy)";
        var length = Math.Min( name.Length, 64 - suffix.Length );
        if ( length < name.Length && char.IsHighSurrogate( name[length - 1] ) )
        {
            length--;
        }

        return name[..length]
                   .TrimEnd( ) +
               suffix;
    }
}
