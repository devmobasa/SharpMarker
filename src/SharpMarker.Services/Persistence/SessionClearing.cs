using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Persistence;

/// <summary>A clear's outcome: the result to go on with and the recovery copy it was given.</summary>
public sealed record SessionClearResult( SessionOperationResult Result, string RecoveryPath )
{
    /// <summary>Whether the recovery copy was published and nothing of the drawing is left at the original path.</summary>
    public bool Cleared => Result.Success && !Result.CleanupPending;
}

/// <summary>
/// Clearing never deletes a drawing outright: the session, with its images, first goes to a <c>.recovery-</c> copy beside it, which
/// recovery discovery and Open both find. Only then are the original root, its backup and its images removed, or replaced by an empty session.
/// </summary>
public static class SessionClearing
{
    private const int RecoveryStemCharacters = 20;

    /// <summary>Moves the session to its recovery copy and leaves no file at its path.</summary>
    public static SessionClearResult Clear( SessionStore store, StoredSession state, SessionOperations operations )
    {
        var recovery = RecoveryPath( store.Path );

        return new( operations.Rename( store, state, recovery ), recovery );
    }

    /// <summary>
    /// Copies the drawing just <paramref name="saved"/> to its recovery copy, then saves an empty session with the same identity over its file,
    /// which is never missing in between. A refused clear goes on with the drawing, saved in its own file, or in the recovery copy when the file
    /// could not take it back. Takes ownership of the saved drawing.
    /// </summary>
    /// <param name="operations">Saves the empty session, and lists it when it has a catalogue.</param>
    /// <param name="copies">Writes the recovery copy, and lists it when it has a catalogue.</param>
    public static SessionClearResult ClearInPlace( SessionStore store, SessionOperationResult saved, Session? initial, SessionOperations operations,
        SessionOperations copies )
    {
        var drawing = saved.Active!;
        var recovery = RecoveryPath( store.Path );
        var copied = copies.SaveAs( store, drawing.Value, recovery );
        if ( copied is not { Success: true, Active: { } copy } )
        {
            copied.Active?.Value.Dispose( );

            return new( Refused( saved, copied, drawing ), recovery );
        }

        var emptied = operations.SaveEmpty( store, drawing.Value, initial );
        if ( emptied.Success )
        {
            copy.Value.Dispose( );
            drawing.Value.Dispose( );

            return new( emptied, recovery );
        }

        var kept = SessionOperations.KeepDrawing( store, drawing, emptied );
        if ( kept is null )
        {
            drawing.Value.Dispose( );

            return new( Refused( saved, emptied, copy ), recovery );
        }

        copies.RemoveSpareCopy( store, kept.Value, copy );
        copy.Value.Dispose( );

        return new( Refused( saved, emptied, kept ), recovery );
    }

    private static SessionOperationResult Refused( SessionOperationResult saved, SessionOperationResult failure, ActiveSession active ) =>
        saved with { Active = active, Error = failure.Error, SaveError = failure.SaveError, Failure = failure.Failure };

    /// <summary>A fresh recovery name beside <paramref name="path"/>, from the start of its name.</summary>
    public static string RecoveryPath( string path, Guid? id = null )
    {
        var stem = Path.GetFileNameWithoutExtension( path );
        var prefix = DocumentNames.Prefix( stem, RecoveryStemCharacters );
        var identifier = (id ?? Guid.NewGuid( )).ToString( ConfigTokens.GuidFormats.Compact );
        var name = $"{prefix}{StorageNames.Recovery}{identifier}{ConfigTokens.PathNames.SessionExtension}";

        return Path.Combine( Path.GetDirectoryName( path )!, name );
    }
}
