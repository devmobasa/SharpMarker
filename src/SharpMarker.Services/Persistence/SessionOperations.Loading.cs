using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Services.Wire;

namespace SharpMarker.Services.Persistence;

public sealed partial class SessionOperations
{
    public SessionOperationResult Open( string path )
    {
        try
        {
            using var store = new SessionStore( path, _files, _time, _policy );
            if ( reserveDestination?.Invoke( store.Path ) == false )
            {
                return new( null, SessionOperationError.Locked );
            }

            var loaded = store.Load( allowMissingImages: true );

            return loaded.Success
                ? Remember( new( store.Path, loaded.Value! ), opened: true )
                : new( null, SessionOperationError.LoadFailed ) { LoadError = loaded.Error, Failure = loaded.Failure };
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException )
        {
            return new( null, SessionOperationError.Io ) { Failure = StorageFailure.From( path, error ) };
        }
    }

    public SessionOperationResult Create( string path, Guid? destinationId = null, Session? initial = null,
        IReadOnlyDictionary<AssetId, byte[]>? newAssets = null, string? label = null ) => PublishNew( path, destinationId, initial, newAssets, null, label );

    /// <param name="label">The name the session carries when it is not the file's.</param>
    private SessionOperationResult PublishNew( string path, Guid? destinationId, Session? initial,
        IReadOnlyDictionary<AssetId, byte[]>? newAssets, StoredSession? snapshot, string? label = null )
    {
        try
        {
            using var store = new SessionStore( path, _files, _time, _policy );
            if ( reserveDestination?.Invoke( store.Path ) == false )
            {
                return new( null, SessionOperationError.Locked );
            }

            var name = label ??
                       System
                           .IO.Path.GetFileNameWithoutExtension( store.Path )
                           .Trim( );

            if ( !SessionNames.IsValid( name ) )
            {
                return new( null, SessionOperationError.InvalidName );
            }

            if ( store.Files.RootOrBackupExists( ) )
            {
                return new( null, SessionOperationError.DestinationExists );
            }

            var admitted = PendingCopy.Begin( store.Path, PendingCopy.CreateSource, Guid.Empty, destinationId, _files );
            if ( admitted is null )
            {
                return new( null, SessionOperationError.Locked );
            }

            var session = initial ?? Session.Create( name, _time );
            session = session with { Info = session.Info with { Id = admitted.Value, Name = name } };
            var saved = store.SaveFromPaths( session, new Dictionary<AssetId, string>( ), newAssets,
                retained: snapshot?.RetainedAssets, missing: snapshot?.MissingAssets );
            if ( saved.Value is null )
            {
                RemoveUnpublishedCopy( store, admitted.Value );
                var error = saved.Error == Persistence.SaveError.Conflict ? SessionOperationError.DestinationExists : SessionOperationError.SaveFailed;

                return new( null, error ) { SaveError = saved.Error, Failure = saved.Failure };
            }

            var created = AdoptCreated( store.Path, saved );

            return created with { Created = created.Active is not null };
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException )
        {
            return new( null, SessionOperationError.Io ) { Failure = StorageFailure.From( path, error ) };
        }
    }

    /// <summary>
    /// Takes ownership of a published root: the result carries it, or it is released before an exception escapes.
    /// A root renamed into place whose directory flush failed is adopted as Save and Save As adopt it.
    /// </summary>
    private SessionOperationResult AdoptCreated( string path, SaveResult saved )
    {
        var value = saved.Value!;
        using var guard = new FailureGuard<StoredSession>( value );
        if ( !saved.Success )
        {
            // Durability is unconfirmed, so the admission record stays to prove this copy's identity after a restart.
            var unconfirmed = new SessionOperationResult( new( path, value ), SessionOperationError.SavedNotFlushed )
            {
                SaveError = saved.Error,
                Failure = saved.Failure
            };

            guard.Keep( );

            return unconfirmed;
        }

        var journalRemoved = PendingCopy.Complete( path, _files );
        var adopted = Remember( new( path, value ), opened: true ) with { CleanupPending = !journalRemoved };
        guard.Keep( );

        return adopted;
    }

    public SessionOperationResult RecordOpened( ActiveSession active ) => Remember( active, opened: true );

    private SessionOperationResult Remember( ActiveSession active, bool opened )
    {
        var result = catalogue?.Record( Entry( active, opened ) );

        return new( active ) { CatalogueDeferred = result is { Success: false } };
    }

    private CatalogueEntry Entry( ActiveSession active, bool opened )
    {
        var info = active.Value.Session.Info;

        return new( info.Id, info.Name, active.Path, info.CreatedUtc, opened ? _time.GetUtcNow( ) : null, active.Value.SavedAtUtc );
    }

    /// <summary>Publishes a separately owned recovery file without entering the primary path's gate or lock.</summary>
    public SessionOperationResult SaveRecovery( StoredSession state, string destination, IReadOnlyDictionary<AssetId, byte[]>? newAssets = null ) =>
        SaveRecovery( state, destination, _policy, newAssets );

    /// <summary>Publishes a prepared checkpoint as an independent recovery file, keeping its remaining undo history.</summary>
    public SessionOperationResult ArchiveRecovery( StoredSession state, string destination, Guid? archiveId = null ) =>
        SaveRecovery( state, destination, SessionStorePolicy.RecoveryCheckpoint, null, archiveId );

    private SessionOperationResult SaveRecovery( StoredSession state, string destination, SessionStorePolicy recoveryPolicy,
        IReadOnlyDictionary<AssetId, byte[]>? newAssets, Guid? archiveId = null )
    {
        using var store = new SessionStore( destination, _files, _time, recoveryPolicy );
        using var snapshot = state with
        {
            Session = state.Session with { Info = state.Session.Info with { Id = archiveId ?? Guid.CreateVersion7( ), CreatedUtc = _time.GetUtcNow( ) } },
            Revision = 0,
            AssetsDir = store.DefaultAssetsDir,
            ReplacementId = null
        };

        var saved = store.SaveRetained( snapshot, newAssets );
        if ( !saved.Success )
        {
            saved.Value?.Dispose( );

            return new( null, SessionOperationError.SaveFailed ) { SaveError = saved.Error, Failure = saved.Failure };
        }

        return new( new( store.Path, saved.Value! ) );
    }

    /// <summary>Copies the owned snapshot to a new destination without reading, pinning or saving its original path.</summary>
    public SessionOperationResult SaveAs( StoredSession state, string destination, IReadOnlyDictionary<AssetId, byte[]>? newAssets = null ) =>
        PublishNew( destination, null, state.Session, newAssets, state ) with { Created = false };

    public SessionOperationResult SaveAs( SessionStore source, StoredSession state, string destination, IReadOnlyDictionary<AssetId, byte[]>? newAssets = null,
        Guid? destinationId = null ) =>
        Copy( source, state, destination, rename: false, newAssets, destinationId );

    public SessionOperationResult Rename( SessionStore source, StoredSession state, string destination ) => Copy( source, state,
        destination, rename: true, null, null );

    /// <summary>Moves a recovery copy back, restoring the removed session's identity, revision, save time and image folder.</summary>
    public SessionOperationResult RestoreMove( SessionStore source, SessionClearResult cleared, ActiveSession original )
    {
        var root = cleared.OriginalRoot;
        if ( root is null || cleared.Result.Active is not { } recovery )
        {
            return new( null, SessionOperationError.SourceChanged );
        }

        return Copy( source, recovery.Value, original.Path, rename: true, null, null, original.Value, root );
    }

    private SessionOperationResult Copy( SessionStore source, StoredSession state, string destination, bool rename,
        IReadOnlyDictionary<AssetId, byte[]>? newAssets, Guid? destinationId, StoredSession? original = null, byte[]? originalRoot = null )
    {
        Guid? cleanupId = null;
        var published = false;
        try
        {
            using var store = new SessionStore( destination, _files, _time, _policy );
            destination = store.Path;
            if ( reserveDestination?.Invoke( destination ) == false )
            {
                return new( null, SessionOperationError.Locked );
            }

            if ( destination == source.Path || store.Files.RootOrBackupExists( ) )
            {
                return new( null, SessionOperationError.DestinationExists );
            }

            var name = Path
                .GetFileNameWithoutExtension( destination )
                .Trim( );

            if ( !SessionNames.IsValid( name ) )
            {
                return new( null, SessionOperationError.InvalidName );
            }

            using var pin = source.ProtectSnapshot( state );
            var captured = CaptureSource( source, state, rename, newAssets );
            if ( captured.Error is not null )
            {
                return captured.Error;
            }

            var snapshot = captured.Snapshot!;
            Guid? admitted;
            try
            {
                var keptId = rename && !state.Detached ? state.Session.Info.Id : destinationId;
                admitted = PendingCopy.Begin( destination, source.Path, state.Session.Info.Id, keptId, _files );
            }
            catch ( IOException error )
            {
                return new( null, SessionOperationError.SaveFailed )
                {
                    SaveError = Persistence.SaveError.Io,
                    Failure = StorageFailure.From( destination, error )
                };
            }

            if ( admitted is null )
            {
                return new( null, SessionOperationError.Locked );
            }

            cleanupId = admitted.Value;
            var info = state.Session.Info with { Name = name, Id = admitted.Value, CreatedUtc = rename ? state.Session.Info.CreatedUtc : _time.GetUtcNow( ) };
            var saved = PublishCopy( store, state, info, snapshot, newAssets, rename, original, originalRoot );

            published = saved.Value is not null;
            if ( saved.Value is not null && !saved.Success )
            {
                return new( new( destination, saved.Value ), SessionOperationError.SavedNotFlushed ) { SaveError = saved.Error, Failure = saved.Failure };
            }

            if ( !saved.Success )
            {
                RemoveUnpublishedCopy( store, info.Id );

                return new( null,
                    saved.Error == Persistence.SaveError.Conflict || saved.Error == Persistence.SaveError.InvalidExisting
                        ? SessionOperationError.DestinationExists
                        : SessionOperationError.SaveFailed )
                { SaveError = saved.Error, Failure = saved.Failure };
            }

            var journalRemoved = PendingCopy.Complete( destination, _files );
            var active = new ActiveSession( destination, saved.Value! );
            var remembered = Remember( active, opened: true );
            if ( !rename )
            {
                return remembered with { CleanupPending = !journalRemoved };
            }

            var removed = RemoveSource( source, state, snapshot );
            var catalogueRemoved = !removed ||
                                   catalogue?.Remove( source.Path )
                                       .Success !=
                                   false;

            return remembered with { CleanupPending = !removed || !journalRemoved, CatalogueDeferred = remembered.CatalogueDeferred || !catalogueRemoved };
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException )
        {
            return new( null, SessionOperationError.Io ) { Failure = StorageFailure.From( destination, error ) };
        }
        finally
        {
            if ( cleanupId is { } id && !published )
            {
                try
                {
                    using var cleanup = new SessionStore( destination, _files, _time, _policy );
                    RemoveUnpublishedCopy( cleanup, id );
                }
                catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException )
                {
                    // Cleanup is best effort when the destination directory disappeared; preserve the original result.
                }
            }
        }
    }

    private static SaveResult PublishCopy( SessionStore store, StoredSession state, SessionInfo info, SourceSnapshot snapshot,
        IReadOnlyDictionary<AssetId, byte[]>? newAssets, bool rename, StoredSession? original, byte[]? originalRoot )
    {
        if ( original is not null )
        {
            return store.RestoreFromPaths( original, snapshot.Assets, originalRoot );
        }

        return store.SaveFromPaths( state.Session with { Info = info }, snapshot.Assets, newAssets, rename ? state.Revision : 0, state.RetainedAssets,
            state.MissingAssets );
    }

    private static (SourceSnapshot? Snapshot, SessionOperationResult? Error) CaptureSource( SessionStore source, StoredSession state, bool rename,
        IReadOnlyDictionary<AssetId, byte[]>? newAssets )
    {
        using var admission = rename ? source.EnterTransfer( ) : null;
        using var lease = rename ? NativeFiles.TryLock( source.Files.WriterLock ) : null;
        if ( rename && lease is null )
        {
            return (null, new( null, SessionOperationError.Locked ));
        }

        var current = rename ? source.ReadForTransfer( ) : new LoadResult( null, LoadError.NotFound );
        using var currentOwner = current.Value;
        if ( rename && current.Success && (current.Value!.Session.Info.Id != state.Session.Info.Id || current.Value.Revision != state.Revision) )
        {
            return (null, new( null, SessionOperationError.SourceChanged ));
        }

        if ( rename && !current.Success )
        {
            return (null, new( null, SessionOperationError.LoadFailed ) { LoadError = current.Error, Failure = current.Failure });
        }

        var folder = source.Files.AssetFolder( state.AssetsDir );
        var assets = new Dictionary<AssetId, string>( );
        foreach ( var id in source.Assets.Reachable( state.Session ) )
        {
            if ( newAssets?.ContainsKey( id ) == true )
            {
                continue;
            }

            if ( TransferSourceExists( source, folder, state.Session.Info.Id, id ) )
            {
                assets[id] = Path.Combine( folder, id.Sha256Hex );
            }
        }

        return (new( assets, rename ? Digest( source.Path ) : null, rename ? Digest( source.Files.Backup ) : null ), null);
    }

    private static bool TransferSourceExists( SessionStore source, string folder, Guid session, AssetId asset )
    {
        try
        {
            return source.Assets.IsOwned( folder, session ) && NativeFiles.IsRegularFile( Path.Combine( folder, asset.Sha256Hex ) );
        }
        catch ( IOException )
        {
            return false;
        }
    }

    private static string? Digest( string path ) => NativeFiles.Exists( path )
        ? WireHash.Of( NativeFiles.ReadRegular( path, StorageLimits.SessionRootBytes ) )
        : null;
}
