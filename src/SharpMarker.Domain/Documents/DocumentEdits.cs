using System.Collections.Immutable;

namespace SharpMarker.Domain;

/// <summary>
/// Page edits, each within its page's board: a new page goes after the shown one on the same board, pages move among their board's pages, and
/// deleting a board's last page leaves the board empty, except Overlay, which always keeps a page.
/// </summary>
public static class DocumentEdits
{
    /// <summary>The most live pages a document holds, not counting the page Overlay always has.</summary>
    public const int SceneLimit = 100;

    public const int DeletedLimit = 10;

    private static int Index( Session session, SceneId id )
    {
        for ( var i = 0; i < session.Document.Scenes.Length; i++ )
        {
            if ( session.Document.Scenes[i].Id == id )
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Whether another live page fits: Overlay's one page is always there and does not count.</summary>
    public static bool Full( Document document ) => document.Scenes.Length - 1 >= SceneLimit;

    /// <summary>"Page N", the first such name the board does not have yet.</summary>
    public static string NewPageName( Document document, BoardId board )
    {
        var names = document
            .PagesOf( board )
            .Select( page => page.Name )
            .ToHashSet( StringComparer.Ordinal );

        var number = 1;
        var name = Scene.NumberedPageName( number );
        while ( names.Contains( name ) )
        {
            number++;
            name = Scene.NumberedPageName( number );
        }

        return name;
    }

    /// <summary>A new page on the shown page's board, after the shown page, and shown.</summary>
    public static EditResult<Session> Create( Session session ) => Create( session, session.Document.Active.Board );

    /// <summary>
    /// A new page on <paramref name="board"/>, after its active page or, on a board without pages, as its first, and shown; refused whole at
    /// the page limit.
    /// </summary>
    public static EditResult<Session> Create( Session session, BoardId board )
    {
        if ( session.Document.FindBoard( board ) is not { } target )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        var page = Scene.Create( NewPageName( session.Document, board ), board: board );

        return Insert( session, page, target.ActivePage is { } active ? Index( session, active ) + 1 : session.Document.Scenes.Length );
    }

    /// <summary>
    /// Adds a page with an empty history at <paramref name="index"/> in the document's order and shows it: a new page, on a live board, and
    /// on Overlay only if it may stand over the live desktop.
    /// </summary>
    internal static EditResult<Session> Insert( Session session, Scene page, int index )
    {
        if ( Full( session.Document ) )
        {
            return new( session, EditRefusal.SceneLimit );
        }

        if ( session.Document.FindBoard( page.Board ) is null ||
             session
                 .Document.AllScenes( )
                 .Any( item => item.Id == page.Id ) ||
             page.Board == BoardId.Overlay && !Overlaid( page.Background ) )
        {
            return new( session, EditRefusal.InvalidValue );
        }

        return new( session with
        {
            Document = (session.Document with { Scenes = session.Document.Scenes.Insert( index, page ) }).Activate( page.Id ),
            Histories = session.Histories.SetItem( page.Id, SceneHistory.Empty )
        } );
    }

    public static EditResult<Session> Duplicate( Session session, SceneId id )
    {
        var index = Index( session, id );
        if ( index < 0 )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        var scene = session.Document.Scenes[index];

        return Insert( session, scene with
        {
            Id = SceneId.New( ),
            Name = CopyName( session.Document, scene, scene.Board ),
            Shapes = SceneEdits.ClonePage( scene.Shapes )
        }, index + 1 );
    }

    /// <summary>
    /// The name a copy of <paramref name="page"/> takes on <paramref name="board"/>: its own when the board has no page by it, else with " copy",
    /// numbered on from 2 until it is free.
    /// </summary>
    internal static string CopyName( Document document, Scene page, BoardId board )
    {
        var names = document
            .PagesOf( board )
            .Select( item => item.Name )
            .ToHashSet( StringComparer.Ordinal );

        var suffix = " copy";
        var number = 2;

        string Name( ) => page.Name[..Math.Min( page.Name.Length, 64 - suffix.Length )] + suffix;

        if ( !names.Contains( page.Name ) )
        {
            return page.Name;
        }

        while ( names.Contains( Name( ) ) )
        {
            suffix = " copy " + number++;
        }

        return Name( );
    }

    public static EditResult<Session> Rename( Session session, SceneId id, string name )
    {
        name = name.Trim( );
        var index = Index( session, id );
        if ( index < 0 )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        if ( name.Length is < 1 or > 64 )
        {
            return new( session, EditRefusal.InvalidName );
        }

        if ( session.Document.Scenes[index].Name == name )
        {
            return new( session, EditRefusal.NoChange );
        }

        return new( session with
        {
            Document = session.Document with { Scenes = session.Document.Scenes.SetItem( index, session.Document.Scenes[index] with { Name = name } ) },
            Histories = session.Histories.SetItem( id, Rewrite( session.Histories[id], page => page with { Name = name } ) )
        } );
    }

    /// <summary>A history with every snapshot of its page changed alike, as a rename or a move to another board changes them.</summary>
    internal static SceneHistory Rewrite( SceneHistory history, Func<Scene, Scene> change ) => history with
    {
        Undo = [.. history.Undo.Select( step => step with { Before = change( step.Before ), After = change( step.After ) } )],
        Redo = [.. history.Redo.Select( step => step with { Before = change( step.Before ), After = change( step.After ) } )]
    };

    public static EditResult<Session> SetBackground( Session session, SceneId id, Background background, ShapeKindRegistry kinds,
        int cap = HistoryEdits.DefaultSteps )
    {
        var index = Index( session, id );
        if ( index < 0 )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        // The commit validates the page, and refuses an invalid one as an invalid value.
        var after = session.Document.Scenes[index] with { Background = background };

        return HistoryEdits.Commit( session, id, after, "Background", kinds, cap: cap );
    }

    /// <summary>
    /// Sets a page that keeps the desktop or a colour from before boards back to its board's look, as an edit that can be undone; its drawings
    /// stay.
    /// </summary>
    public static EditResult<Session> UseBoardLook( Session session, SceneId id, ShapeKindRegistry kinds, int cap = HistoryEdits.DefaultSteps )
    {
        var page = session.Document.Scenes.FirstOrDefault( scene => scene.Id == id );
        if ( page is null )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        if ( page.Background is not (TransparentBackground or BoardBackground) )
        {
            return new( session, EditRefusal.NoChange );
        }

        return HistoryEdits.Commit( session, id, page with { Background = new InheritBackground( ) }, "Use board appearance", kinds,
            cap: cap );
    }

    /// <summary>
    /// Moves a page <paramref name="places"/> places earlier, when negative, or later among the pages of its own board; one place swaps it
    /// with its neighbour.
    /// </summary>
    public static EditResult<Session> Reorder( Session session, SceneId id, int places )
    {
        var index = Index( session, id );
        if ( index < 0 )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        var scenes = session.Document.Scenes;
        var page = scenes[index];
        var siblings = scenes
            .Where( scene => scene.Board == page.Board )
            .ToList( );

        var place = siblings.IndexOf( page ) + places;
        if ( places == 0 || place < 0 || place >= siblings.Count )
        {
            return new( session, EditRefusal.NoChange );
        }

        // It takes the place of the page it moves to, which with those between moves one place back toward where it was.
        var builder = scenes.ToBuilder( );
        builder.RemoveAt( index );
        builder.Insert( builder.IndexOf( siblings[place] ) + (places > 0 ? 1 : 0), page );

        return new( session with { Document = session.Document with { Scenes = builder.ToImmutable( ) } } );
    }

    /// <summary>
    /// Puts a page in the bin. Its board goes on with the next page, else the one before; a board left without pages is empty, and Overlay is
    /// shown if it was. Overlay's only page leaves a new empty page in its place.
    /// </summary>
    public static EditResult<Session> Delete( Session session, SceneId id, DateTimeOffset deletedUtc )
    {
        var index = Index( session, id );
        if ( index < 0 )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        var document = session.Document;
        var page = document.Scenes[index];
        var heir = Heir( document, page );
        var histories = session.Histories;
        var scenes = document.Scenes.RemoveAt( index );
        if ( heir is null && page.Board == BoardId.Overlay )
        {
            heir = Scene.Create( NewPageName( document with { Scenes = scenes }, BoardId.Overlay ) );
            scenes = scenes.Insert( index, heir );
            histories = histories.Add( heir.Id, SceneHistory.Empty );
        }

        var deleted = document.DeletedScenes.Add( new( page, index, deletedUtc ) );
        var offsets = session.PageOffsets;
        if ( deleted.Length > DeletedLimit )
        {
            // The oldest deleted page goes for good, with its history and where it was moved to.
            histories = histories.Remove( deleted[0].Scene.Id );
            offsets = offsets.Remove( deleted[0].Scene.Id );
            deleted = deleted.RemoveAt( 0 );
        }

        var boards = document
            .Boards.Select( board => board.ActivePage == id ? board with { ActivePage = heir?.Id } : board )
            .ToImmutableArray( );

        var result = document with { Boards = boards, Scenes = scenes, DeletedScenes = deleted };
        if ( document.ActiveScene == id )
        {
            result = result.Activate( heir?.Id ?? result.FindBoard( BoardId.Overlay )!.ActivePage!.Value );
        }

        return new( session with { Document = result, Histories = histories, PageOffsets = offsets } );
    }

    /// <summary>
    /// Brings back the newest deleted page, where it stood, onto its own board while that board is live; otherwise onto the shown board, or
    /// onto Whiteboard for a picture when that is Overlay.
    /// </summary>
    public static EditResult<Session> Restore( Session session, int limit = BoardEdits.DefaultLimit )
    {
        if ( session.Document.DeletedScenes.IsEmpty )
        {
            return new( session, EditRefusal.NoDeletedScene );
        }

        if ( Full( session.Document ) )
        {
            return new( session, EditRefusal.SceneLimit );
        }

        var deleted = session.Document.DeletedScenes[^1];
        var working = session with
        {
            Document = session.Document with { DeletedScenes = session.Document.DeletedScenes.RemoveAt( session.Document.DeletedScenes.Length - 1 ) }
        };

        var board = working.Document.FindBoard( deleted.Scene.Board )
                        ?.Id ??
                    working.Document.ActiveBoard.Id;

        var history = working.Histories.GetValueOrDefault( deleted.Scene.Id, SceneHistory.Empty );
        if ( board == BoardId.Overlay && !MayStandOnOverlay( working, deleted.Scene ) )
        {
            board = BoardId.Whiteboard;
            var made = BoardEdits.WithBuiltIn( working, board, limit );
            if ( !made.Success )
            {
                return new( session, made.Refusal );
            }

            working = made.Value;
        }

        var document = working.Document;

        var page = board == deleted.Scene.Board ? deleted.Scene : deleted.Scene with { Board = board };
        var histories = working.Histories;
        if ( board != deleted.Scene.Board && histories.ContainsKey( page.Id ) )
        {
            histories = histories.SetItem( page.Id, Rewrite( history, snapshot => snapshot with { Board = board } ) );
        }

        var candidate = working with
        {
            Document =
            (document with { Scenes = document.Scenes.Insert( Math.Clamp( deleted.OriginalIndex, 0, document.Scenes.Length ), page ) }).Activate( page.Id ),
            Histories = histories
        };

        return ImageSceneEdits.WithinBudget( candidate, Kinds.KindCatalog.Create( ) ) ? new( candidate ) : new( session, EditRefusal.AssetBudget );
    }

    /// <summary>The page a board goes on with when <paramref name="page"/> leaves it: the next of its pages, else the one before, else none.</summary>
    internal static Scene? Heir( Document document, Scene page )
    {
        var siblings = document
            .PagesOf( page.Board )
            .ToList( );

        var position = siblings.FindIndex( item => item.Id == page.Id );

        return position + 1 < siblings.Count ? siblings[position + 1] : position > 0 ? siblings[position - 1] : null;
    }

    /// <summary>Whether a page, and every state its history can undo or redo it to, may stand over the live desktop.</summary>
    public static bool MayStandOnOverlay( Session session, Scene page )
    {
        var history = session.Histories.GetValueOrDefault( page.Id, SceneHistory.Empty );
        var states = history
            .Undo.Concat( history.Redo )
            .SelectMany( step => new[] { step.Before, step.After } )
            .Append( page );

        return states.All( state => Overlaid( state.Background ) );
    }

    /// <summary>
    /// Whether a page may stand on Overlay, over the live desktop: anything but a picture, which only a baked layer with a fully transparent
    /// underlay may be.
    /// </summary>
    public static bool Overlaid( Background background ) => background is not ImageBackground image || image.Underlay is { A: 0 };
}
