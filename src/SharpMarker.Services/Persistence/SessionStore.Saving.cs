using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Services.Persistence;

public sealed partial class SessionStore
{
    public SaveResult Save( Session session, long expectedRevision, IReadOnlyDictionary<AssetId, byte[]>? newAssets = null, string? assetsDir = null ) =>
        SaveCore( session, expectedRevision, newAssets, assetsDir, null, 0,
            null );

    internal SaveResult SaveFromPaths( Session session, IReadOnlyDictionary<AssetId, string> sources, IReadOnlyDictionary<AssetId, byte[]>? newAssets,
        long initialRevision = 0, IReadOnlyDictionary<AssetId, RetainedAsset>? retained = null, ImmutableHashSet<AssetId>? missing = null ) =>
        SaveCore( session, 0, newAssets, DefaultAssetsDir, sources, initialRevision,
            retained, missing );

    /// <summary>
    /// Saves <paramref name="state"/> over another drawing and leaves nothing of that drawing behind: the written root becomes the backup
    /// too, and the images that only the replaced drawing held are collected.
    /// </summary>
    internal SaveResult SaveReplacing( StoredSession state ) =>
        SaveCore( state.Session, state.Revision, null, state.AssetsDir, null, 0,
            state.RetainedAssets, state.MissingAssets, leavesNothing: true );

    internal SaveResult SaveRetained( StoredSession state, IReadOnlyDictionary<AssetId, byte[]>? newAssets ) =>
        SaveCore( state.Session, state.Revision, newAssets, state.AssetsDir, null, 0,
            state.RetainedAssets, state.MissingAssets, replacementId: state.ReplacementId );

    private SaveResult SaveCore( Session session, long expectedRevision, IReadOnlyDictionary<AssetId, byte[]>? newAssets, string? assetsDir,
        IReadOnlyDictionary<AssetId, string>? sources, long initialRevision, IReadOnlyDictionary<AssetId, RetainedAsset>? retained,
        ImmutableHashSet<AssetId>? missing = null, Guid? replacementId = null, bool leavesNothing = false )
    {
        var fileId = session.Info.Id;
        if ( replacementId is { } id )
        {
            session = session with { Info = session.Info with { Id = id } };
            assetsDir = Files.OwnAssetsDir( id );
        }

        // A board that keeps its pages to itself is written without them: the root, the asset files and what is collected after follow the
        // session as written, while the session handed back is the one given, holding every image it shows, written or not.
        var given = session;
        session = Policy.PreserveCheckpointPages ? session : BoardEdits.Saved( session );
        leavesNothing |= !ReferenceEquals( given, session );
        session = Policy.LimitHistory( session );
        var trimmed = !ReferenceEquals( given, session );
        lock ( Gate )
        {
            StoredSession? published = null;
            var transient = new List<RetainedAsset>( );
            try
            {
                using var lease = _operations.TryLock( Files.WriterLock );
                if ( lease is null )
                {
                    return new( null, SaveError.Locked );
                }

                if ( sources is not null && Files.RootOrBackupExists( ) )
                {
                    return new( null, SaveError.Conflict );
                }

                var current = _roots.Facts( Path );
                var backup = _roots.Facts( Files.Backup );
                var revision = Math.Max( current.Revision, backup.Revision );
                var admission = AdmitSave( current, backup, fileId, expectedRevision, revision );
                if ( admission is not null )
                {
                    return new( null, admission );
                }

                assetsDir = ExistingAssetsDir( assetsDir, current, backup );
                if ( !current.Success && !backup.Success )
                {
                    assetsDir = Assets.FolderForNew( assetsDir, session.Info.Id );
                }

                if ( !SessionCodec.SafeAssetsDirectory( assetsDir ) )
                {
                    return new( null, SaveError.InvalidDocument );
                }

                // Every image the session given shows, written or not, is held from the folder it uses or known to be missing, so one only pages kept
                // to themselves show is held before its file goes.
                var reached = Assets.Reachable( given );
                var prepared = Assets.Gather( given, reached, newAssets, sources, assetsDir, retained, transient );
                var absent = MissingReferences( reached, missing, prepared, newAssets );
                if ( prepared.Count + absent.Count != reached.Count )
                {
                    return new( null, SaveError.MissingAsset );
                }

                var written = WrittenImages( session, given, reached );
                session = Pruned( session, written );
                revision = Math.Max( revision, initialRevision );
                var savedAt = _time.GetUtcNow( );
                var root = SessionCodec.Encode( session, checked(revision + 1), assetsDir, savedAt, Policy.MaximumPersistedUndoDepth );
                if ( root.Length > StorageLimits.SessionRootBytes )
                {
                    // Never publish a root that loading would refuse; the previous root stays current.
                    return RefuseSize( SaveError.TooLarge, StorageLimits.SessionRootBytes, root.Length );
                }

                var bytes = SessionFileCodec.Pack( root, Policy );
                if ( bytes.Length > Policy.MaximumFileBytes )
                {
                    return RefuseSize( SaveError.FileSizeCap, Policy.MaximumFileBytes, bytes.Length );
                }

                var folder = Files.AssetFolder( assetsDir );
                if ( !Assets.Prepare( folder, session.Info.Id, sources is not null ) )
                {
                    return new( null, SaveError.Io );
                }

                if ( !Assets.Publish( folder, session, prepared, sources, transient, absent ) )
                {
                    return new( null, SaveError.MissingAsset );
                }

                if ( !backup.Success && backup.Error != LoadError.NotFound && NativeFiles.IsRegularFile( Files.Backup ) )
                {
                    _roots.Quarantine( Files.Backup );
                }

                // While a board keeps its pages to itself, or a drawing is replaced, the backup is the root just written rather than the one it
                // replaces, so it does not hold them.
                var linked = BacksUpReplacedRoot( leavesNothing ) && _roots.BackUp( current );
                published = PublishRoot( trimmed ? Pruned( given, reached ) : session, revision + 1, assetsDir, savedAt, bytes, prepared,
                    absent );

                // Whatever the replaced root was, also one a load set aside: an older backup must not keep the pages either.
                if ( BacksUpWrittenRoot( leavesNothing ) )
                {
                    _roots.BackUpPublished( );
                }

                _roots.RememberPublished( RootFacts.Written( session, revision + 1, assetsDir, written ), linked ? current : null );

                // One flush makes both new names durable: the backup holds the replaced root and the root the written one, each already on disk.
                _operations.FlushDirectory( Files.Directory );

                return CollectAfterSave( folder, session.Info.Id, written, published, current, backup );
            }
            catch ( AssetCapacityException )
            {
                return new( published, SaveError.AssetLimit );
            }
            catch ( ArgumentException )
            {
                return new( published, SaveError.InvalidDocument );
            }
            catch ( Exception error ) when ( IsIo( error ) || error is OverflowException )
            {
                return new( published, SaveError.Io ) { Failure = StorageFailure.From( Path, error ) };
            }
            finally
            {
                DisposeAssets( transient );
                if ( published is null )
                {
                    Assets.Forget( );
                }
            }
        }
    }

    private SaveResult RefuseSize( SaveError error, long limit, long size ) =>
        new( null, error ) { Failure = StorageFailure.From( Path, new FileTooLargeException( Path, limit, size ) ) };

    /// <summary>
    /// Whether the policy keeps the root a save replaces as the backup; a save that leaves nothing of that root keeps the written one instead.
    /// </summary>
    private bool BacksUpReplacedRoot( bool leavesNothing ) => !leavesNothing && Policy.KeepBackup;

    /// <summary>
    /// Whether the written root becomes the backup, so a board that keeps its pages to itself leaves none in it, nor does a replaced drawing.
    /// With backups off a backup left from before is still replaced, so it cannot keep those pages either.
    /// </summary>
    private bool BacksUpWrittenRoot( bool leavesNothing ) => leavesNothing && (Policy.KeepBackup || NativeFiles.Exists( Files.Backup ));

    /// <summary>The images the written session holds: the given session's, unless saving left part of it out.</summary>
    private HashSet<AssetId> WrittenImages( Session written, Session given, HashSet<AssetId> reached ) =>
        ReferenceEquals( written, given ) ? reached : Assets.Reachable( written );

    /// <summary>The session with only the assets it reaches, as <paramref name="live"/> lists them.</summary>
    private static Session Pruned( Session session, IReadOnlySet<AssetId> live )
    {
        return session with
        {
            Document = session.Document with
            {
                Assets = session
                    .Document.Assets.Where( pair => live.Contains( pair.Key ) )
                    .ToImmutableDictionary( )
            }
        };
    }

    /// <summary>The requested folder, else the one the current root or its backup names, else this path's default.</summary>
    private string ExistingAssetsDir( string? requested, RootFacts current, RootFacts backup ) =>
        requested ?? current.AssetsDir ?? backup.AssetsDir ?? DefaultAssetsDir;

    private static ImmutableHashSet<AssetId> MissingReferences( IReadOnlySet<AssetId> reached, ImmutableHashSet<AssetId>? missing,
        Dictionary<AssetId, RetainedAsset> prepared, IReadOnlyDictionary<AssetId, byte[]>? supplied ) =>
        (missing ?? [])
        .Intersect( reached )
        .Except( prepared.Keys )
        .Except( supplied?.Keys ?? [] )
        .ToImmutableHashSet( );

    private StoredSession PublishRoot( Session session, long revision, string assetsDir, DateTimeOffset savedAt, byte[] bytes,
        Dictionary<AssetId, RetainedAsset> prepared, ImmutableHashSet<AssetId> missing )
    {
        _roots.Publish( bytes );

        return new( session, revision, assetsDir, savedAt ) { MissingAssets = missing, RetainedAssets = prepared.ToImmutableDictionary( ) };
    }

    private SaveError? AdmitSave( RootFacts current, RootFacts backup, Guid fileId, long expectedRevision, long revision )
    {
        if ( !current.Success && current.Error != LoadError.NotFound || backup.Error is LoadError.UnsupportedSchema or LoadError.WrongKind )
        {
            return SaveError.InvalidExisting;
        }

        if ( revision != expectedRevision || current.Success && current.SessionId != fileId )
        {
            return SaveError.Conflict;
        }

        return null;
    }

    private SaveResult CollectAfterSave( string folder, Guid id, IReadOnlySet<AssetId> written, StoredSession published, RootFacts primary, RootFacts backup )
    {
        try
        {
            var collected = Collect( folder, written );
            published.AssetBytes = Assets.CountBytes( folder, id );
            Assets.Keep( written, primary.Reachable, backup.Reachable );

            return new( published ) { CleanupDeferred = !collected };
        }
        catch ( Exception error ) when ( IsIo( error ) )
        {
            return new( published ) { CleanupDeferred = true };
        }
    }

    /// <summary>
    /// Collects what a save left behind: the root's unfinished writes, then the images in <paramref name="folder"/> that neither the written
    /// root, a pinned snapshot nor a recovery root beside it holds. A recovery root that does not read stops collection, deleting no image.
    /// </summary>
    private bool Collect( string folder, IReadOnlySet<AssetId> written )
    {
        _roots.CollectTemporaries( );
        var retained = Assets.PinnedWith( written );
        var archives = Files
            .DamagedCopies( )
            .Append( Files.Backup );

        foreach ( var archive in archives )
        {
            if ( !File.Exists( archive ) )
            {
                continue;
            }

            var root = _roots.Facts( archive );
            if ( !root.Success )
            {
                return false; // Unknown recoverable roots prevent collection.
            }

            if ( root.AssetsDir == System.IO.Path.GetFileName( folder ) )
            {
                retained.UnionWith( root.Assets );
            }
        }

        Assets.Collect( folder, retained );

        return true;
    }

    private static void DisposeAssets( IEnumerable<RetainedAsset> assets )
    {
        foreach ( var asset in assets )
        {
            asset.Dispose( );
        }
    }
}
