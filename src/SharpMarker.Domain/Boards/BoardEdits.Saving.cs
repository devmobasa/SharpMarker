using System.Collections.Immutable;
using System.Security.Cryptography;

namespace SharpMarker.Domain;

/// <summary>What is written of boards that keep their pages to themselves.</summary>
public static partial class BoardEdits
{
    /// <summary>
    /// The session as it is written: a board that does not save its pages (<see cref="Board.Persist"/> off), live or deleted, is written
    /// without them, their histories, where they were moved to, or its pages in the bin, and so opens with no pages next time. The live
    /// desktop's board written so keeps one empty page, as it always has one; a page shown on such a board is written as showing the live
    /// desktop's page. The session in memory is left as it is.
    /// </summary>
    /// <param name="session">The current session to project for storage.</param>
    /// <param name="stableOverlayPage">Reuse the same generated empty Overlay page across checkpoint projections and retries.</param>
    public static Session Saved( Session session, bool stableOverlayPage = false )
    {
        var document = session.Document;
        var unsaved = document
            .Boards.Where( board => !board.Persist )
            .Select( board => board.Id )
            .Concat( document
                .DeletedBoards.Where( deleted => !deleted.Board.Persist )
                .Select( deleted => deleted.Board.Id ) )
            .ToHashSet( );

        if ( unsaved.Count == 0 )
        {
            return session;
        }

        var dropped = document
            .AllScenes( )
            .Where( page => unsaved.Contains( page.Board ) )
            .Select( page => page.Id )
            .ToHashSet( );

        var scenes = document
            .Scenes.Where( page => !unsaved.Contains( page.Board ) )
            .ToImmutableArray( );

        var histories = session.Histories.RemoveRange( dropped );
        var overlay = document.FindBoard( BoardId.Overlay )!.ActivePage;
        if ( unsaved.Contains( BoardId.Overlay ) )
        {
            var blank = Scene.CreateFirstPage( );
            if ( stableOverlayPage )
            {
                blank = blank with { Id = SavedOverlayPage( session.Info.Id, histories ) };
            }

            scenes = scenes.Insert( 0, blank );
            histories = histories.Add( blank.Id, SceneHistory.Empty );
            overlay = blank.Id;
        }

        return session with
        {
            Document = document with
            {
                Boards =
                [
                    .. document.Boards.Select( board =>
                        !unsaved.Contains( board.Id ) ? board : board with { ActivePage = board.Id == BoardId.Overlay ? overlay : null } )
                ],
                Scenes = scenes,
                ActiveScene = unsaved.Contains( document.Active.Board ) ? overlay!.Value : document.ActiveScene,
                DeletedScenes = [.. document.DeletedScenes.Where( deleted => !unsaved.Contains( deleted.Scene.Board ) )],
                DeletedBoards =
                [
                    .. document.DeletedBoards.Select( deleted =>
                        !unsaved.Contains( deleted.Board.Id ) ? deleted : deleted with { Board = deleted.Board with { ActivePage = null }, Pages = [] } )
                ]
            },
            Histories = histories,
            PageOffsets = session.PageOffsets.RemoveRange( dropped )
        };
    }

    private static SceneId SavedOverlayPage( Guid session, ImmutableDictionary<SceneId, SceneHistory> histories )
    {
        var seed = session.ToByteArray( );
        while ( true )
        {
            seed = SHA256.HashData( seed );
            var id = new SceneId( new Guid( seed.AsSpan( 0, 16 ) ) );
            if ( id.Value != Guid.Empty && !histories.ContainsKey( id ) )
            {
                return id;
            }
        }
    }
}
