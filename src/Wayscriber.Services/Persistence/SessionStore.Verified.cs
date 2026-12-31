using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;

namespace Wayscriber.Services.Persistence;

public sealed partial class SessionStore
{
    private const int RetainedRegistryCapacity = 512;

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
        var otherRoot = preferBackup ? primary : backup;
        var chosenRoot = preferBackup ? backup : primary;
        var keepOther = CanKeepOtherWarm( otherRoot, chosenRoot );
        var (otherRefusal, otherVerified) = VerifyOther( otherRoot, keepOther );
        try
        {
            if ( otherRefusal is { } other )
            {
                return new( null, other );
            }

            // Keep the other root's leases alive across Admit so shared images hit RetainedAsset's registry.
            // Assets.Forget already cleared the store cache, so Admit still verifies folder ownership and retains only chosen images.
            var chosen = AdmitChosen( chosenRoot, ref otherVerified );
            using var chosenOwner = chosen.Value;
            if ( Incomplete( chosen ) is { } refused )
            {
                return new( null, refused );
            }

            return chosen with { Value = chosen.Value!.Retain( ) };
        }
        finally
        {
            otherVerified?.Dispose( );
        }
    }

    private LoadResult AdmitChosen( LoadResult chosenRoot, ref StoredSession? otherVerified )
    {
        try
        {
            return Assets.Admit( chosenRoot, complete: true );
        }
        catch ( AssetCapacityException ) when ( otherVerified is not null )
        {
            otherVerified.Dispose( );
            otherVerified = null;

            return Assets.Admit( chosenRoot, complete: true );
        }
    }

    private static bool CanKeepOtherWarm( LoadResult other, LoadResult chosen )
    {
        if ( !other.Success || !chosen.Success )
        {
            return false;
        }

        var distinct = new HashSet<AssetId>( other.Value!.Session.Document.Assets.Keys );
        distinct.UnionWith( chosen.Value!.Session.Document.Assets.Keys );

        return distinct.Count <= RetainedRegistryCapacity;
    }

    /// <summary>
    /// Why the root already <paramref name="decoded"/> cannot be relied on once its images are read too; null when it is absent or every
    /// image is intact. The store cache is always cleared afterward; leases stay open only when the caller asks to warm the chosen read.
    /// </summary>
    private (LoadError? Refusal, StoredSession? Verified) VerifyOther( LoadResult decoded, bool keepWarm )
    {
        if ( !decoded.Success )
        {
            return (null, null);
        }

        var read = Assets.Verify( decoded );
        Assets.Forget( );
        var refusal = Incomplete( read );
        if ( refusal is not null || !keepWarm )
        {
            read.Value?.Dispose( );

            return (refusal, null);
        }

        return (null, read.Value);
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
