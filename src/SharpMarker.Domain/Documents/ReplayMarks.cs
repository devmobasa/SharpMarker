using System.Collections.Immutable;

namespace SharpMarker.Domain;

/// <summary>
/// A page's replay marks: one start and one end, each kept on the history step it was set after, so undo, redo and saving carry it and it goes when its step
/// falls off the undo limit. Setting a mark changes no drawing and adds no step.
/// </summary>
public static class ReplayMarks
{
    /// <summary>Marks the drawing as it stands as the start. An end at or before it goes, as it no longer ends anything.</summary>
    public static Session SetStart( Session session, SceneId id )
    {
        var history = session.Histories[id];
        var undo = history.Undo.Select( step => step with { MarksStart = false, MarksEnd = false } );
        var redo = history.Redo.Select( step => step with { MarksStart = false } );

        return With( session, id, Marked( [.. undo], step => step with { MarksStart = true } ), [.. redo] );
    }

    /// <summary>Marks the drawing as it stands as the end. A start on that step or a step undone since no longer starts anything, and goes.</summary>
    public static Session SetEnd( Session session, SceneId id )
    {
        var history = session.Histories[id];
        var undo = history.Undo.Select( step => step with { MarksEnd = false } );
        var redo = history.Redo.Select( step => step with { MarksStart = false, MarksEnd = false } );

        return With( session, id, Marked( [.. undo], step => step with { MarksStart = false, MarksEnd = true } ), [.. redo] );
    }

    public static Session Clear( Session session, SceneId id )
    {
        var history = session.Histories[id];
        var undo = history.Undo.Select( Unmarked );
        var redo = history.Redo.Select( Unmarked );

        return With( session, id, [.. undo], [.. redo] );
    }

    public static bool HasAny( SceneHistory history ) => history.Undo.Any( IsMarked ) || history.Redo.Any( IsMarked );

    private static bool IsMarked( HistoryStep step ) => step.MarksStart || step.MarksEnd;

    private static HistoryStep Unmarked( HistoryStep step ) => step with { MarksStart = false, MarksEnd = false };

    private static ImmutableArray<HistoryStep> Marked( ImmutableArray<HistoryStep> undo, Func<HistoryStep, HistoryStep> mark )
    {
        if ( undo.IsEmpty )
        {
            return undo;
        }

        return undo.SetItem( undo.Length - 1, mark( undo[^1] ) );
    }

    private static Session With( Session session, SceneId id, ImmutableArray<HistoryStep> undo, ImmutableArray<HistoryStep> redo ) =>
        session with { Histories = session.Histories.SetItem( id, new( undo, redo ) ) };
}
