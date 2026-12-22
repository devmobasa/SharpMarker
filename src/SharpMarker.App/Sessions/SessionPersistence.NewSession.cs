using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

/// <summary>A new session whose file does not exist until something is drawn in it, so a run that draws nothing leaves nothing behind.</summary>
internal sealed partial class SessionPersistence
{
    /// <summary>Whether the session in use has no file yet, which its first save makes, with an entry in the recent list.</summary>
    internal bool StartsNew { get; private set; }

    /// <summary>
    /// Startup only: the overlay continues in a new session at <paramref name="path"/>, where nothing is saved yet. Nothing is read, written or
    /// reserved until the first save. The file in use until now is released as it is.
    /// </summary>
    internal void StartNew( string path )
    {
        _ownership?.Dispose( );
        _ownership = null;
        _stored?.Dispose( );
        _stored = null;
        ActivePath = path;
        DamagedCopies = DamagedSessionCopies.None;
        _catalogue = Recent;
        StartsNew = true;
    }

    /// <summary>Whether <paramref name="snapshot"/> is a new session without a drawing, which is not worth a file. Boards and pages are not counted.</summary>
    internal bool IsUnused( Session snapshot ) => StartsNew && !HoldsDrawing( snapshot );

    private static bool HoldsDrawing( Session session )
    {
        if ( !session.Document.Assets.IsEmpty )
        {
            return true;
        }

        foreach ( var (_, history) in session.Histories )
        {
            if ( !history.Undo.IsEmpty || !history.Redo.IsEmpty )
            {
                return true;
            }
        }

        foreach ( var scene in session.Document.Scenes )
        {
            if ( !scene.Shapes.IsEmpty )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The recent list after a save that added a file to it, for the session panel; default after any other save.</summary>
    private static System.Collections.Immutable.ImmutableArray<RecentSessionItem> ListAfter( SessionOperationResult result, bool startsNew,
        SessionCatalogue? recent )
    {
        var added = result.ConflictCopy || startsNew && result.Active is not null;

        return added && recent is not null ? RecentSessions.Read( recent ) : default;
    }
}
