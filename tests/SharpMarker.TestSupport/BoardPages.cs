using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.TestSupport;

/// <summary>Documents and sessions built by hand for tests, arranged the way boards require.</summary>
public static class BoardPages
{
    /// <summary>
    /// The session with <paramref name="pages"/> in place of its pages, arranged as boards require: a picture page on Overlay, which stands
    /// over the live desktop, moves to Whiteboard with its history; Overlay gets an empty page when it has none; each board opens on its first
    /// page; <paramref name="active"/>, or else the first page, is shown; and every page has a history.
    /// </summary>
    public static Session WithPages( this Session session, IEnumerable<Scene> pages, SceneId? active = null )
    {
        var moved = new HashSet<SceneId>( );
        var arranged = new List<Scene>( );
        foreach ( var page in pages )
        {
            var picture = page.Board == BoardId.Overlay && !DocumentEdits.Overlaid( page.Background );
            if ( picture )
            {
                moved.Add( page.Id );
            }

            arranged.Add( picture ? page with { Board = BoardId.Whiteboard } : page );
        }

        if ( !arranged.Any( page => page.Board == BoardId.Overlay ) )
        {
            arranged.Add( Scene.Create( "Desktop" ) );
        }

        var boards = session.Document.Boards.Select( board => board with
        {
            ActivePage = arranged.FirstOrDefault( page => page.Board == board.Id )
                ?.Id
        } );

        var document = (session.Document with { Boards = [.. boards], Scenes = [.. arranged] }).Activate( active ?? arranged[0].Id );
        var histories = session.Histories;
        foreach ( var page in arranged )
        {
            var history = histories.GetValueOrDefault( page.Id, SceneHistory.Empty );
            histories = histories.SetItem( page.Id, moved.Contains( page.Id ) ? OnWhiteboard( history ) : history );
        }

        return session with { Document = document, Histories = histories };
    }

    private static SceneHistory OnWhiteboard( SceneHistory history )
    {
        static Scene Moved( Scene snapshot ) => snapshot with { Board = BoardId.Whiteboard };

        static ImmutableArray<HistoryStep> Steps( ImmutableArray<HistoryStep> steps ) =>
            [.. steps.Select( step => step with { Before = Moved( step.Before ), After = Moved( step.After ) } )];

        return new( Steps( history.Undo ), Steps( history.Redo ) );
    }
}
