namespace SharpMarker.Domain;

/// <summary>Adding, naming, pinning and ordering boards.</summary>
public static partial class BoardEdits
{
    /// <summary>"board-N", the first such id no live or deleted board has.</summary>
    public static BoardId NewId( Document document )
    {
        var taken = Taken( document );
        var number = 1;
        while ( taken.Contains( new( ProtocolNames.Board + number ) ) )
        {
            number++;
        }

        return new( ProtocolNames.Board + number );
    }

    /// <summary>
    /// A new board's name no live board has: "Board N" for a blank one, else the name of the board it starts as, then "2", "3" and on after it
    /// once that is taken.
    /// </summary>
    public static string NewName( Document document, string? template = null )
    {
        var names = document
            .Boards.Select( board => board.Name )
            .ToHashSet( StringComparer.Ordinal );

        if ( template is not null && !names.Contains( template ) )
        {
            return template;
        }

        var number = template is null ? 1 : 2;
        while ( names.Contains( Numbered( template ?? "Board", number ) ) )
        {
            number++;
        }

        return Numbered( template ?? "Board", number );
    }

    /// <summary>A name with a number after it, cut short where needed so the whole stays within a name's 64 characters.</summary>
    private static string Numbered( string name, int number )
    {
        var suffix = " " + number.ToString( System.Globalization.CultureInfo.InvariantCulture );
        var cut = Math.Min( name.Length, 64 - suffix.Length );
        if ( cut < name.Length && char.IsHighSurrogate( name[cut - 1] ) )
        {
            // A character outside the basic plane, such as an emoji, is cut whole, never between its halves.
            cut--;
        }

        return name[..cut]
                   .TrimEnd( ) +
               suffix;
    }

    /// <summary>
    /// Adds <paramref name="board"/> after the shown board, or after the last with <paramref name="atEnd"/>, with no pages until it is first
    /// opened; refused at <paramref name="limit"/> boards. It keeps its id when no board has it and it is not a built-in board's, as a
    /// template's board does, so starting on that template again opens it; otherwise it gets one of its own.
    /// </summary>
    public static EditResult<Session> Create( Session session, Board board, int limit = DefaultLimit, bool atEnd = false )
    {
        var document = session.Document;
        if ( document.Boards.Length >= Math.Min( limit, DocumentValidator.BoardLimit ) )
        {
            return new( session, EditRefusal.BoardLimit );
        }

        var name = board.Name.Trim( );
        if ( name.Length is < 1 or > 64 )
        {
            return new( session, EditRefusal.InvalidName );
        }

        var added = board with
        {
            Id = board.Id.IsValid &&
                 !Taken( document )
                     .Contains( board.Id ) &&
                 BoardTemplates.BuiltIns.All( item => item.Id != board.Id )
                ? board.Id
                : NewId( document ),
            Name = name,
            ActivePage = null
        };

        var index = atEnd ? document.Boards.Length : document.Boards.IndexOf( document.ActiveBoard ) + 1;

        return new( session with { Document = document with { Boards = document.Boards.Insert( index, added ) } } );
    }

    public static EditResult<Session> Rename( Session session, BoardId id, string name ) => Change( session, id, board =>
    {
        name = name.Trim( );

        return name.Length is < 1 or > 64 ? null : board with { Name = name };
    }, EditRefusal.InvalidName );

    /// <summary>
    /// Gives a board the name, look, pen, pin and saving of <paramref name="edited"/> at once, as the board editor keeps them: a name of 1 to
    /// 64 characters, valid paper, and the live desktop's look left transparent and plain. Which page it opens on stays its own.
    /// </summary>
    public static EditResult<Session> Edit( Session session, Board edited )
    {
        var name = edited.Name.Trim( );
        if ( name.Length is < 1 or > 64 )
        {
            return new( session, EditRefusal.InvalidName );
        }

        return Change( session, edited.Id,
            board => !edited.Look.Paper.IsValid || board.Id == BoardId.Overlay && edited.Look != board.Look
                ? null
                : board with
                {
                    Name = name,
                    Look = edited.Look,
                    Pen = edited.Pen,
                    Pinned = edited.Pinned,
                    Persist = edited.Persist
                }, EditRefusal.InvalidValue );
    }

    /// <summary>Pins a board to the top of lists, or unpins it.</summary>
    public static EditResult<Session> Pin( Session session, BoardId id, bool pinned ) =>
        Change( session, id, board => board with { Pinned = pinned }, EditRefusal.InvalidValue );

    /// <summary>
    /// Moves a board <paramref name="places"/> places earlier, when negative, or later among the boards listed beside it, the pinned among the
    /// pinned and the others among the others, so it moves in lists as they show it; one place swaps it with its neighbour.
    /// </summary>
    public static EditResult<Session> Reorder( Session session, BoardId id, int places )
    {
        var boards = session.Document.Boards;
        if ( session.Document.FindBoard( id ) is not { } board )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        var group = boards
            .Where( item => item.Pinned == board.Pinned )
            .ToList( );

        var place = group.IndexOf( board ) + places;
        if ( places == 0 || place < 0 || place >= group.Count )
        {
            return new( session, EditRefusal.NoChange );
        }

        // It takes the place of the board it moves to, which with those between moves one place back toward where it was.
        var builder = boards.ToBuilder( );
        builder.Remove( board );
        builder.Insert( builder.IndexOf( group[place] ) + (places > 0 ? 1 : 0), board );

        return new( session with { Document = session.Document with { Boards = builder.ToImmutable( ) } } );
    }

    /// <summary>A board changed by <paramref name="change"/>, which returns null for a value it refuses with <paramref name="invalid"/>.</summary>
    private static EditResult<Session> Change( Session session, BoardId id, Func<Board, Board?> change, EditRefusal invalid )
    {
        var board = session.Document.FindBoard( id );
        if ( board is null )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        var changed = change( board );
        if ( changed is null )
        {
            return new( session, invalid );
        }

        if ( changed == board )
        {
            return new( session, EditRefusal.NoChange );
        }

        return new( session with { Document = session.Document with { Boards = session.Document.Boards.Replace( board, changed ) } } );
    }

    private static HashSet<BoardId> Taken( Document document ) =>
        [.. document.Boards.Select( board => board.Id ), .. document.DeletedBoards.Select( deleted => deleted.Board.Id )];
}
