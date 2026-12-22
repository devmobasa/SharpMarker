using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Persistence;

/// <summary>A clear's outcome: the durable move's result and the recovery copy it was given.</summary>
public sealed record SessionClearResult( SessionOperationResult Result, string RecoveryPath )
{
    /// <summary>The published root before the move, when an overlay clear may need to restore it byte for byte.</summary>
    internal byte[]? OriginalRoot { get; init; }

    /// <summary>Whether the recovery copy was published and the original root, backup and image folder removed.</summary>
    public bool Cleared => Result.Success && !Result.CleanupPending;
}

/// <summary>
/// Clearing never deletes a drawing outright: the session first moves, with its images, to a <c>.recovery-</c> copy beside it, which
/// recovery discovery and Open both find, and only then are the original root, its backup and its image folder removed.
/// </summary>
public static class SessionClearing
{
    private const int RecoveryStemCharacters = 20;

    public static SessionClearResult Clear( SessionStore store, StoredSession state, SessionOperations operations, bool preserveOriginal = false )
    {
        var recovery = RecoveryPath( store.Path );
        try
        {
            var original = preserveOriginal ? store.ReadRootForRestore( state ) : null;
            if ( preserveOriginal && original is null )
            {
                return new( new( null, SessionOperationError.SourceChanged ), recovery );
            }

            return new( operations.Rename( store, state, recovery ), recovery ) { OriginalRoot = original };
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return new( new( null, SessionOperationError.Io ) { Failure = StorageFailure.From( store.Path, error ) }, recovery );
        }
    }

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
