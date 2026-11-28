namespace SharpMarker.Domain;

public static class HistoryEdits
{
    /// <summary>Undo steps kept per page unless the configuration asks for another number.</summary>
    public const int DefaultSteps = 200;

    /// <summary>The most undo steps any page keeps, whatever is asked.</summary>
    public const int MaximumSteps = 1000;

    /// <summary>
    /// Replaces a page of <paramref name="session"/>, a session that passed validation, with <paramref name="after"/> as one undo step. The
    /// page it replaces passed with it, so only the shapes the page did not hold are inspected, with any that show an image.
    /// </summary>
    public static EditResult<Session> Commit( Session session, SceneId id, Scene after, string label, ShapeKindRegistry kinds, string? squashKey = null,
        int cap = DefaultSteps, DateTimeOffset? at = null )
    {
        var index = Index( session, id );
        if ( index < 0 )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        var before = session.Document.Scenes[index];
        if ( cap < 1 || after.Id != id || after.Board != before.Board )
        {
            return new( session, EditRefusal.InvalidValue );
        }

        if ( !DocumentValidator.ValidatePage( before, after, session.Document.Assets, kinds )
                .IsEmpty )
        {
            return new( session, EditRefusal.InvalidValue );
        }

        if ( SceneEquality.Equivalent( before, after, kinds ) )
        {
            return new( session, EditRefusal.NoChange );
        }

        var undo = session.Histories[id].Undo;
        HistoryStep? squashed = null;
        if ( session.Histories[id].Redo.IsEmpty &&
             squashKey is not null &&
             !undo.IsEmpty &&
             undo[^1].SquashKey == squashKey &&
             SceneEquality.Equivalent( undo[^1].After, before, kinds ) )
        {
            squashed = undo[^1];
            before = squashed.Before;
            undo = undo.RemoveAt( undo.Length - 1 );
        }

        if ( !SceneEquality.Equivalent( before, after, kinds ) )
        {
            undo = undo.Add( new( label, before, after, squashKey )
            {
                At = at,
                MarksStart = squashed?.MarksStart ?? false,
                MarksEnd = squashed?.MarksEnd ?? false
            } );
        }

        cap = Math.Min( cap, MaximumSteps );
        if ( undo.Length > cap )
        {
            undo = undo.RemoveRange( 0, undo.Length - cap );
        }

        return Update( session, index, after, new SceneHistory( undo, [] ) );
    }

    public static EditResult<Session> Undo( Session session, SceneId id, ShapeKindRegistry kinds ) => Replay( session, id, kinds, undo: true );

    public static EditResult<Session> Redo( Session session, SceneId id, ShapeKindRegistry kinds ) => Replay( session, id, kinds, undo: false );

    /// <summary>
    /// Every undo step of the scene at once, as Wayscriber's Undo all: the steps move to Redo, so Redo brings them back one at a
    /// time and Redo all all of them. A step the image budget refuses stops it there; the steps before it stay undone.
    /// </summary>
    public static EditResult<Session> UndoAll( Session session, SceneId id, ShapeKindRegistry kinds ) => ReplayAll( session, id, kinds, undo: true );

    /// <summary>Every redo step of the scene at once; as <see cref="UndoAll"/>, a refused step stops it there.</summary>
    public static EditResult<Session> RedoAll( Session session, SceneId id, ShapeKindRegistry kinds ) => ReplayAll( session, id, kinds, undo: false );

    private static EditResult<Session> ReplayAll( Session session, SceneId id, ShapeKindRegistry kinds, bool undo )
    {
        var result = Replay( session, id, kinds, undo );
        if ( !result.Success )
        {
            return result;
        }

        while ( Replay( result.Value, id, kinds, undo ) is { Success: true } next )
        {
            result = next;
        }

        return result;
    }

    private static EditResult<Session> Replay( Session session, SceneId id, ShapeKindRegistry kinds, bool undo )
    {
        var index = Index( session, id );
        if ( index < 0 )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        var history = session.Histories[id];
        var source = undo ? history.Undo : history.Redo;
        if ( source.IsEmpty )
        {
            return new( session, EditRefusal.NoHistory );
        }

        var step = source[^1];
        var shown = session.Document.Scenes[index];
        if ( !SceneEquality.Equivalent( shown, undo ? step.After : step.Before, kinds ) )
        {
            return new( session, EditRefusal.InvalidHistory );
        }

        var next = undo
            ? new SceneHistory( history.Undo.RemoveAt( history.Undo.Length - 1 ), history.Redo.Add( step ) )
            : new SceneHistory( history.Undo.Add( step ), history.Redo.RemoveAt( history.Redo.Length - 1 ) );

        var target = undo ? step.Before : step.After;
        var replayed = Update( session, index, target, next );

        // A step can bring back images that later edits made room for. It follows the shared budget like any edit that adds images,
        // so every published session can still be saved; a session already over it may still step back towards it.
        if ( ImageSceneEdits.ReplayRefusal( session, replayed.Value, shown, target, kinds ) is { } refusal )
        {
            return new( session, refusal );
        }

        return replayed;
    }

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

    private static EditResult<Session> Update( Session session, int index, Scene scene, SceneHistory history ) => new( session with
    {
        Document = session.Document with { Scenes = session.Document.Scenes.SetItem( index, scene ) },
        Histories = session.Histories.SetItem( scene.Id, history )
    } );
}
