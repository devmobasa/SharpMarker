using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Services.Persistence;

public sealed partial class SessionStore
{
    /// <summary>
    /// Reads the root <see cref="Load"/> would open, after verifying the JSON of the root and its backup and every image either references,
    /// with no recovery at all: a damaged or newer-schema root or backup, a missing or altered image, or history that would be cut short is
    /// reported, never set aside, renamed, repaired or written. Nothing beside the session changes except its writer lock file. An action
    /// that only reads a session, or must leave it exactly as it was when it refuses, reads it this way.
    /// </summary>
    public LoadResult ReadVerified( )
    {
        lock ( Gate )
        {
            try
            {
                using var lease = _operations.TryLock( Files.WriterLock );
                if ( lease is null )
                {
                    return new( null, LoadError.Locked );
                }

                return ReadVerifiedLocked( );
            }
            catch ( AssetCapacityException )
            {
                Assets.Forget( );

                return new( null, LoadError.AssetLimit );
            }
            catch ( Exception error ) when ( IsIo( error ) )
            {
                Assets.Forget( );

                return new( null, LoadError.Io ) { Failure = StorageFailure.From( Path, error ) };
            }
        }
    }

    private LoadResult ReadVerifiedLocked( )
    {
        var primary = _roots.Read( Path );
        using var primaryOwner = primary.Value;
        var backup = _roots.Read( Files.Backup );
        using var backupOwner = backup.Value;
        if ( (Damage( primary ) ?? Damage( backup )) is { } damage )
        {
            return new( null, damage );
        }

        if ( !primary.Success && !backup.Success )
        {
            return new( null, LoadError.NotFound );
        }

        var preferBackup = backup.Success && (!primary.Success || backup.Value!.Revision > primary.Value!.Revision);
        if ( VerifiedRefusal( preferBackup ? primary : backup ) is { } other )
        {
            return new( null, other );
        }

        // The other root's images were released once checked; the chosen root is admitted only whole, history and all.
        var chosen = Assets.Admit( preferBackup ? backup : primary, complete: true );
        using var chosenOwner = chosen.Value;
        if ( Incomplete( chosen ) is { } refused )
        {
            return new( null, refused );
        }

        return chosen with { Value = chosen.Value!.Retain( ) };
    }

    /// <summary>
    /// Why the root already <paramref name="decoded"/> cannot be relied on once its images are read too; null when it is absent or every
    /// image is intact. It is not the root being opened, so the images verified for it are released again.
    /// </summary>
    private LoadError? VerifiedRefusal( LoadResult decoded )
    {
        if ( !decoded.Success )
        {
            return null;
        }

        var read = Assets.Verify( decoded );
        using var owner = read.Value;
        Assets.Forget( );

        return Incomplete( read );
    }

    /// <summary>A root that is present but cannot be decoded or is of a newer version; a missing root is not damage.</summary>
    private static LoadError? Damage( LoadResult root ) => root.Error is null or LoadError.NotFound ? null : root.Error;

    /// <summary>A root whose images could not all be verified, or whose history loading would cut short at a missing image.</summary>
    private static LoadError? Incomplete( LoadResult root )
    {
        if ( !root.Success )
        {
            return root.Error;
        }

        return root.HistoryWarnings.IsEmpty ? null : LoadError.MissingAsset;
    }
}
