using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Wire;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Persistence;

public sealed partial class SessionOperations
{
    /// <summary>
    /// Removes only an unchanged, published create whose durability failed, before Clear restores its original. A changed root, backup,
    /// image folder or admission record is left alone; the caller can continue in its recovery copy when restoration is refused.
    /// </summary>
    public bool DiscardFailedCreate( SessionOperationResult result )
    {
        if ( result is not { Created: true, Error: SessionOperationError.SavedNotFlushed, Active: { } active } )
        {
            return false;
        }

        try
        {
            using var store = new SessionStore( active.Path, _files, _time, _policy );
            var root = store.ReadRootForRestore( active.Value );
            if ( root is null || PendingCopy.ReadCreateId( active.Path ) != active.Value.Session.Info.Id || !CanDiscardFolder( store, active.Value ) )
            {
                return false;
            }

            var snapshot = new SourceSnapshot( new( ), WireHash.Of( root ), null );
            if ( !RemoveSource( store, active.Value, snapshot ) )
            {
                return false;
            }

            return PendingCopy.Complete( active.Path, _files );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return false;
        }
    }

    /// <summary>Whether the folder holds nothing but this create's images. One beside damaged copies is kept whole, so it may hold more.</summary>
    private static bool CanDiscardFolder( SessionStore store, StoredSession state ) => store.Files.HasDamagedCopies( ) || OnlyCreatedAssets( store, state );

    private static bool OnlyCreatedAssets( SessionStore store, StoredSession state ) => Directory
        .EnumerateFiles( store.Files.AssetFolder( state.AssetsDir ) )
        .All( file => IsMarkerOrCreated( Path.GetFileName( file ), state ) );

    private static bool IsMarkerOrCreated( string name, StoredSession state ) =>
        SessionFiles.IsOwnerMarker( name ) || state.RetainedAssets.Keys.Any( id => id.Sha256Hex == name );

    /// <summary>
    /// Removes an unchanged root and its backup, then its image folder. A folder that belongs to another file stays as it is, and so does one
    /// beside damaged copies, which may still need its images. Any other folder that cannot be removed whole refuses before anything is removed.
    /// </summary>
    private bool RemoveSource( SessionStore source, StoredSession state, SourceSnapshot snapshot )
    {
        try
        {
            using var lease = NativeFiles.TryLock( source.Files.WriterLock );
            if ( lease is null )
            {
                return false;
            }

            if ( Digest( source.Path ) != snapshot.Primary || Digest( source.Files.Backup ) != snapshot.Backup )
            {
                return false;
            }

            var folder = source.Files.AssetFolder( state.AssetsDir );
            var parent = source.Files.Directory;
            var removesFolder = !state.Detached && !source.Files.HasDamagedCopies( ) && Directory.Exists( folder );
            if ( removesFolder && !IsRemovable( source, folder, state.Session.Info.Id ) )
            {
                return false;
            }

            if ( snapshot.Primary is not null )
            {
                _files.Delete( source.Path );
            }

            if ( snapshot.Backup is not null )
            {
                _files.Delete( source.Files.Backup );
            }

            _files.FlushDirectory( parent );
            if ( !removesFolder )
            {
                return true;
            }

            foreach ( var asset in Directory.GetFiles( folder ) )
            {
                _files.Delete( asset );
            }

            _files.DeleteDirectory( folder );
            _files.FlushDirectory( parent );

            return true;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return false;
        }
    }

    private static bool IsRemovable( SessionStore store, string folder, Guid id ) => store.Assets.IsOwned( folder, id ) && OnlyAssetFiles( folder );

    private static bool OnlyAssetFiles( string folder ) => !Directory
                                                               .EnumerateDirectories( folder )
                                                               .Any( ) &&
                                                           Directory
                                                               .EnumerateFiles( folder )
                                                               .All( IsAssetFolderEntry );

    private static bool IsAssetFolderEntry( string path ) => NativeFiles.IsRegularFile( path ) && IsImageOrMarker( Path.GetFileName( path ) );

    /// <summary>The marker, an image or an image still being written.</summary>
    private static bool IsImageOrMarker( string name ) =>
        SessionFiles.IsOwnerMarker( name ) || SessionFiles.IsAssetTemporary( name ) || SessionFiles.IsAssetFile( name );

    private void RemoveUnpublishedCopy( SessionStore store, Guid id )
    {
        try
        {
            using var lease = NativeFiles.TryLock( store.Files.WriterLock );
            if ( lease is null || store.Files.RootOrBackupExists( ) )
            {
                return;
            }

            var folder = store.Files.AssetFolder( store.DefaultAssetsDir );
            if ( !Directory.Exists( folder ) || store.Files.HasDamagedCopies( ) )
            {
                PendingCopy.Complete( store.Path, _files );

                return;
            }

            if ( !IsRemovable( store, folder, id ) )
            {
                return;
            }

            foreach ( var asset in Directory.GetFiles( folder ) )
            {
                _files.Delete( asset );
            }

            _files.DeleteDirectory( folder );
            _files.FlushDirectory( Path.GetDirectoryName( store.Path )! );
            PendingCopy.Complete( store.Path, _files );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            /* The source remains authoritative. */
        }
    }

    public SessionOperationResult SaveOrConflict( SessionStore source, StoredSession state, IReadOnlyDictionary<AssetId, byte[]>? newAssets = null )
    {
        var saved = source.SaveRetained( state, newAssets );
        if ( saved.Value is not null && !saved.Success )
        {
            return new( new( source.Path, saved.Value ), SessionOperationError.SavedNotFlushed ) { SaveError = saved.Error, Failure = saved.Failure };
        }

        if ( saved.Success )
        {
            return Remember( new( source.Path, saved.Value! ), opened: false );
        }

        if ( saved.Error is not (Persistence.SaveError.Conflict or Persistence.SaveError.InvalidExisting) )
        {
            return new( null, SessionOperationError.SaveFailed ) { SaveError = saved.Error, Failure = saved.Failure };
        }

        var stem = Path.GetFileNameWithoutExtension( source.Path );
        var destination = SessionNames.FreePath( source.Files.Directory, stem, $" (conflict {SessionNames.Dated( _time.GetUtcNow( ) )})" );
        var copied = Copy( source, state, destination, rename: false, newAssets, null );

        return copied.Active is { } active ? RecordConflict( copied, active ) : copied;
    }

    private SessionOperationResult RecordConflict( SessionOperationResult copied, ActiveSession active )
    {
        var recorded = catalogue is null && Conflicts is { } list ? list.Record( Entry( active, opened: true ) ) : null;

        return copied with { ConflictPath = active.Path, CatalogueDeferred = copied.CatalogueDeferred || recorded is { Success: false } };
    }

    public SessionOperationResult Switch( SessionStore source, StoredSession state, string target, IReadOnlyDictionary<AssetId, byte[]>? newAssets = null )
    {
        var saved = SaveOrConflict( source, state, newAssets );
        if ( !saved.Success )
        {
            return saved;
        }

        var opened = Open( target );
        if ( opened.Success )
        {
            saved.Active!.Value.Dispose( );
        }

        return opened.Success
            ? opened with { ConflictPath = saved.ConflictPath }
            : saved with { Error = SessionOperationError.LoadFailed, LoadError = opened.LoadError, Failure = opened.Failure };
    }
}
