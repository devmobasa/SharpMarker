using Wayscriber.Config.Storage;

namespace Wayscriber.Services.Persistence;

public sealed partial class SessionStore
{
    /// <summary>Lifetime admission for a live session or offline mutation, separate from short writer transactions.</summary>
    public IDisposable? TryAcquireOwnership( ) => _operations.TryLock( Files.LiveLock );

    /// <summary>Attempts live ownership once without waiting.</summary>
    public IDisposable? TryAcquireOwnershipOnce( ) => NativeFiles.TryLockOnce( Files.LiveLock );

    /// <summary>Lifetime admission does not enter a session's read/write gate.</summary>
    public static IDisposable? TryAcquireOwnership( string path ) => NativeFiles.TryLock( new SessionFiles( ResolvePath( path ) ).LiveLock );

    /// <summary>Lifetime admission using <paramref name="files"/>' lock retry budget.</summary>
    public static IDisposable? TryAcquireOwnership( string path, FileOperations files )
    {
        ArgumentNullException.ThrowIfNull( files );

        return files.TryLock( new SessionFiles( ResolvePath( path ) ).LiveLock );
    }

    /// <summary>Attempts live ownership of <paramref name="path"/> once without waiting.</summary>
    public static IDisposable? TryAcquireOwnershipOnce( string path ) => NativeFiles.TryLockOnce( new SessionFiles( ResolvePath( path ) ).LiveLock );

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

                // A backup that its header shows to be no newer than a readable root is decoded only when that root's images cannot be admitted.
                // The next save reads it whole, on its worker, before it relies on it.
                var skipsBackup = primary.Value is { } root && _roots.IsBackupNoNewerThan( root.Revision );
                var backup = skipsBackup ? new( null, LoadError.NotFound ) : _roots.Read( Files.Backup );
                using var backupOwner = backup.Value;
                if ( backup.Error is LoadError.UnsupportedSchema or LoadError.WrongKind )
                {
                    return backup;
                }

                // Verify and retain pixels only for the candidate being opened.
                // A backup is an on-disk recovery root, not a second live snapshot owned by Load.
                var preferBackup = backup.Success && (!primary.Success || backup.Value!.Revision > primary.Value!.Revision);
                var chosenPath = preferBackup ? Files.Backup : Path;
                var chosen = Assets.Admit( preferBackup ? backup : primary, allowMissingImages );
                using var chosenOwner = chosen.Value;
                if ( !chosen.Success )
                {
                    var skipped = skipsBackup ? _roots.Read( Files.Backup ) : null;
                    using var skippedOwner = skipped?.Value;
                    var fallback = Assets.Admit( preferBackup ? primary : skipped ?? backup, allowMissingImages );
                    using var fallbackOwner = fallback.Value;
                    if ( !fallback.Success )
                    {
                        return chosen;
                    }

                    var copy = SetAside( chosenPath, chosen.Error );
                    var replaced = preferBackup ? null : new OpenedBackup( chosen.Error!.Value, copy );

                    return Opened( fallback, replaced ) with { RecoveredFromBackup = !preferBackup };
                }

                OpenedBackup? unread = null;
                if ( !primary.Success && preferBackup )
                {
                    unread = new( primary.Error!.Value, SetAside( Path, primary.Error ) );
                }

                if ( primary.Success && !backup.Success && backup.Error != LoadError.NotFound && NativeFiles.IsRegularFile( Files.Backup ) )
                {
                    _roots.Quarantine( Files.Backup );
                }

                return Opened( chosen, unread ) with { RecoveredFromBackup = preferBackup };
            }
            catch ( AssetCapacityException )
            {
                return new( null, LoadError.AssetLimit );
            }
            catch ( Exception error ) when ( IsIo( error ) )
            {
                return new( null, LoadError.Io ) { Failure = StorageFailure.From( Path, error ) };
            }
        }
    }

    /// <summary>
    /// Keeps a root or backup that failed with <paramref name="error"/> under a damaged-copy name, which it returns; none without a file.
    /// </summary>
    private string? SetAside( string path, LoadError? error ) =>
        error != LoadError.NotFound && NativeFiles.IsRegularFile( path ) ? _roots.Quarantine( path ) : null;

    /// <summary>The session a load hands out, with what the load could not give the user back.</summary>
    private LoadResult Opened( LoadResult admitted, OpenedBackup? replaced )
    {
        var value = admitted.Value! with { OpenedBackup = replaced, LostUndo = admitted.HistoryWarnings };

        return WithShapeLimit( admitted with { Value = value } );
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
            return new( null, LoadError.Io ) { Failure = StorageFailure.From( path, error ) };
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
