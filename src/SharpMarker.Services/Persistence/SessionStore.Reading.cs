using SharpMarker.Config.Storage;

namespace SharpMarker.Services.Persistence;

public sealed partial class SessionStore
{
    /// <summary>Lifetime admission for a live session or offline mutation, separate from short writer transactions.</summary>
    public IDisposable? TryAcquireOwnership( ) => TryAcquireOwnership( Path );

    /// <summary>Lifetime admission does not enter a session's read/write gate.</summary>
    public static IDisposable? TryAcquireOwnership( string path ) => NativeFiles.TryLock( new SessionFiles( ResolvePath( path ) ).LiveLock );

    public static string ResolvePath( string path )
    {
        var resolved = System.IO.Path.Combine( NativeFiles.ResolvePath( System.IO.Path.GetDirectoryName( System.IO.Path.GetFullPath( path ) )! ),
            System.IO.Path.GetFileName( path ) );

        if ( !OperatingSystem.IsWindows( ) )
        {
            return resolved;
        }

        // An existing file can have an alternate short name. A backup also retains the original root name when the root is missing.
        if ( NativeFiles.IsRegularFile( resolved ) )
        {
            return NativeFiles.ResolvePath( resolved );
        }

        var backup = resolved + StorageNames.BackupSuffix;

        return NativeFiles.IsRegularFile( backup ) ? NativeFiles.ResolvePath( backup )[..^StorageNames.BackupSuffix.Length] : resolved;
    }

    public LoadResult Load( bool allowMissingImages = false )
    {
        lock ( Gate )
        {
            try
            {
                if ( !Files.RootOrBackupExists( ) )
                {
                    return new( null, Directory.Exists( Path ) ? LoadError.Io : LoadError.NotFound );
                }

                using var lease = _operations.TryLock( Files.WriterLock );
                if ( lease is null )
                {
                    return new( null, LoadError.Locked );
                }

                var primary = _roots.Read( Path );
                using var primaryOwner = primary.Value;
                if ( primary.Error is LoadError.UnsupportedSchema or LoadError.WrongKind )
                {
                    return primary;
                }

                var backup = _roots.Read( Files.Backup );
                using var backupOwner = backup.Value;
                if ( backup.Error is LoadError.UnsupportedSchema or LoadError.WrongKind )
                {
                    return backup;
                }

                // Decode both envelopes, but verify and retain pixels only for the candidate being opened.
                // A backup is an on-disk recovery root, not a second live snapshot owned by Load.
                var preferBackup = backup.Success && (!primary.Success || backup.Value!.Revision > primary.Value!.Revision);
                var chosenPath = preferBackup ? Files.Backup : Path;
                var chosen = Assets.Admit( preferBackup ? backup : primary, allowMissingImages );
                using var chosenOwner = chosen.Value;
                if ( !chosen.Success )
                {
                    var fallback = Assets.Admit( preferBackup ? primary : backup, allowMissingImages );
                    using var fallbackOwner = fallback.Value;
                    if ( !fallback.Success )
                    {
                        return chosen;
                    }

                    if ( chosen.Error != LoadError.NotFound && NativeFiles.IsRegularFile( chosenPath ) )
                    {
                        _roots.Quarantine( chosenPath );
                    }

                    return WithShapeLimit( fallback with { Value = fallback.Value!.Retain( ), RecoveredFromBackup = !preferBackup } );
                }

                if ( !primary.Success && preferBackup && primary.Error != LoadError.NotFound && NativeFiles.IsRegularFile( Path ) )
                {
                    _roots.Quarantine( Path );
                }

                if ( primary.Success && !backup.Success && backup.Error != LoadError.NotFound && NativeFiles.IsRegularFile( Files.Backup ) )
                {
                    _roots.Quarantine( Files.Backup );
                }

                return WithShapeLimit( chosen with { Value = chosen.Value!.Retain( ), RecoveredFromBackup = preferBackup } );
            }
            catch ( AssetCapacityException )
            {
                return new( null, LoadError.AssetLimit );
            }
            catch ( Exception error ) when ( IsIo( error ) )
            {
                return new( null, LoadError.Io ) { IoFailure = error };
            }
        }
    }

    /// <summary>Reads a published root without recovery, asset I/O or filesystem changes.</summary>
    public LoadResult Inspect( bool backup = false )
    {
        var path = backup ? Files.Backup : Path;
        try
        {
            return NativeFiles.Exists( path ) ? _roots.Decode( path ) : new( null, LoadError.NotFound );
        }
        catch ( Exception error ) when ( IsIo( error ) )
        {
            return new( null, LoadError.Io ) { IoFailure = error };
        }
    }

    // Transfer admission uses the same I/O gate before taking flock, matching Save/Load lock order.
    internal IDisposable EnterTransfer( )
    {
        if ( !System.Threading.Monitor.TryEnter( Gate ) )
        {
            TransferWaiting?.Invoke( );
            System.Threading.Monitor.Enter( Gate );
        }

        return new TransferAdmission( Gate );
    }

    internal LoadResult ReadForTransfer( )
    {
        lock ( Gate )
        {
            var primary = _roots.Read( Path );
            using var primaryOwner = primary.Value;
            var backup = _roots.Read( Files.Backup );
            using var backupOwner = backup.Value;
            if ( primary.Error is LoadError.UnsupportedSchema or LoadError.WrongKind )
            {
                return primary;
            }

            if ( backup.Error is LoadError.UnsupportedSchema or LoadError.WrongKind )
            {
                return backup;
            }

            var useBackup = backup.Success && (!primary.Success || backup.Value!.Revision > primary.Value!.Revision);

            return Assets.Verify( useBackup ? backup : primary, allowMissingImages: true );
        }
    }
}
