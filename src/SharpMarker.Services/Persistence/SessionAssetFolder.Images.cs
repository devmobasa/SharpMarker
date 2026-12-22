using System.Collections.Immutable;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Services.Persistence;

internal sealed partial class SessionAssetFolder
{
    /// <summary>
    /// The images verified against their recorded size and hash, by path, each holding its file open. A candidate root's images are always
    /// verified from an empty cache, and its admission settles what the cache keeps; saves verify through it and keep what they wrote.
    /// </summary>
    private readonly Dictionary<string, RetainedAsset> _verified = new( StringComparer.Ordinal );

    /// <summary>
    /// Verifies the images a decoded root holds from an empty cache, so nothing verified for another candidate root is trusted: each image
    /// a page shows must be in the root's folder with its recorded size and hash, or, when <paramref name="allowMissingImages"/>, absent. That
    /// also opens a root whose folder is missing or belongs to another file; the session is then <see cref="StoredSession.Detached"/>.
    /// History is cut back to its last step whose images all verify. The cache then holds what was verified.
    /// </summary>
    public LoadResult Verify( LoadResult decoded, bool allowMissingImages = false )
    {
        Forget( );

        return ReadAssets( decoded, allowMissingImages );
    }

    /// <summary>
    /// Admits a candidate root as <see cref="Verify"/> reads it. The cache then keeps only the images an admitted root holds, and pinned
    /// ones, or nothing when it is refused: when it does not read, or, if <paramref name="complete"/> asks, when its history had to be cut.
    /// </summary>
    public LoadResult Admit( LoadResult decoded, bool allowMissingImages = false, bool complete = false )
    {
        var admitted = Verify( decoded, allowMissingImages );
        if ( admitted.Success && (!complete || admitted.HistoryWarnings.IsEmpty) )
        {
            Keep( Reachable( admitted.Value!.Session ) );
        }
        else
        {
            Forget( );
        }

        return admitted;
    }

    /// <summary>Keeps the verified images that <paramref name="reached"/> or a recovery root still holds, or a snapshot pins.</summary>
    public void Keep( IReadOnlySet<AssetId> reached, params IReadOnlySet<AssetId>?[] recoveryRoots )
    {
        var retained = new HashSet<AssetId>( reached );
        foreach ( var root in recoveryRoots )
        {
            if ( root is not null )
            {
                retained.UnionWith( root );
            }
        }

        foreach ( var pin in Pins )
        {
            retained.UnionWith( pin );
        }

        foreach ( var path in _verified
                     .Keys.Where( path => !retained.Contains( _verified[path].Id ) || !NativeFiles.Exists( path ) )
                     .ToArray( ) )
        {
            if ( _verified.Remove( path, out var removed ) )
            {
                removed.Dispose( );
            }
        }
    }

    /// <summary>Releases every verified image.</summary>
    public void Forget( )
    {
        foreach ( var asset in _verified.Values )
        {
            asset.Dispose( );
        }

        _verified.Clear( );
    }

    /// <summary>
    /// The content of every image <paramref name="reached"/> names that the session's table lists: bytes supplied with the save, a source
    /// file a copy names, the image already verified in <paramref name="assetsDir"/>, or one the session retains. Each is leased into
    /// <paramref name="transient"/>, which the caller releases.
    /// </summary>
    public Dictionary<AssetId, RetainedAsset> Gather( Session session, IReadOnlySet<AssetId> reached, IReadOnlyDictionary<AssetId, byte[]>? supplied,
        IReadOnlyDictionary<AssetId, string>? sources, string assetsDir, IReadOnlyDictionary<AssetId, RetainedAsset>? retained, List<RetainedAsset> transient )
    {
        // A save publishes only what editing could have built: the shared asset count and byte budgets, checked before any asset is read.
        if ( ImageSceneEdits.BudgetRefusal( session, reached, kinds ) is not null )
        {
            throw new AssetCapacityException( );
        }

        var result = new Dictionary<AssetId, RetainedAsset>( );
        foreach ( var id in reached )
        {
            if ( !session.Document.Assets.TryGetValue( id, out var info ) )
            {
                continue;
            }

            RetainedAsset? content = null;
            if ( supplied?.TryGetValue( id, out var bytes ) == true )
            {
                content = RetainedAsset.FromBytes( info, bytes );
                if ( content is not null )
                {
                    transient.Add( content );
                }
            }
            else
            {
                var path = sources?.GetValueOrDefault( id ) ?? Path.Combine( files.AssetFolder( assetsDir ), id.Sha256Hex );
                if ( NativeFiles.IsRegularFile( path ) )
                {
                    content = VerifiedAsset( path, info );
                }

                content ??= retained?.GetValueOrDefault( id );
            }

            if ( content is not null )
            {
                var lease = content.Retain( );
                transient.Add( lease );
                result[id] = lease;
            }
        }

        return result;
    }

    /// <summary>
    /// Puts every image the session's table lists in <paramref name="folder"/> before a root that names them is published: one already there
    /// is verified, one a copy's source file names is linked where it can be, and the rest are written. False when an image is neither
    /// prepared nor known to be missing, or the one already there does not verify.
    /// </summary>
    public bool Publish( string folder, Session session, Dictionary<AssetId, RetainedAsset> prepared, IReadOnlyDictionary<AssetId, string>? sources,
        List<RetainedAsset> transient, ImmutableHashSet<AssetId> missing )
    {
        foreach ( var info in session.Document.Assets.Values )
        {
            if ( !prepared.TryGetValue( info.Id, out var content ) )
            {
                var absentPath = Path.Combine( folder, info.Id.Sha256Hex );
                if ( missing.Contains( info.Id ) && !NativeFiles.Exists( absentPath ) && !Directory.Exists( absentPath ) )
                {
                    continue;
                }

                return false;
            }

            var destination = Path.Combine( folder, info.Id.Sha256Hex );
            if ( NativeFiles.Exists( destination ) )
            {
                var existing = VerifiedAsset( destination, info );
                if ( existing is null )
                {
                    return false;
                }

                var lease = existing.Retain( );
                transient.Add( lease );
                prepared[info.Id] = lease;

                continue;
            }

            var linked = sources?.TryGetValue( info.Id, out var source ) == true && content.Matches( source ) && operations.Link( source, destination );
            if ( !linked )
            {
                PublishAsset( destination, content );
            }

            var durable = RetainedAsset.Open( destination, info, verify: linked );
            if ( durable is null )
            {
                return false;
            }

            var pinned = durable.Retain( );
            transient.Add( pinned );
            prepared[info.Id] = pinned;
            CacheVerified( destination, durable );
        }

        // The images' names are durable before a root that needs them is published. Any writer, another process too, may have named an image
        // here and failed before its own flush, and a directory's timestamps are too coarse to tell, so a root with images always flushes the folder.
        if ( !session.Document.Assets.IsEmpty )
        {
            operations.FlushDirectory( folder );
        }

        return true;
    }

    /// <summary>Publishes an image beside the others, never over one; the folder is flushed once for all the images a save adds.</summary>
    private void PublishAsset( string path, RetainedAsset content ) => operations.Publish( path, content.CopyTo, replace: false, flushDirectory: false );

    private LoadResult ReadAssets( LoadResult loaded, bool allowMissingImages )
    {
        if ( !loaded.Success )
        {
            return loaded;
        }

        var value = loaded.Value!;

        // Storage admits only what editing could have built: the shared asset count and byte budgets, from the declared sizes
        // that each referenced file is then verified against.
        if ( ImageSceneEdits.BudgetRefusal( value.Session, kinds ) is not null )
        {
            return new( null, LoadError.AssetLimit );
        }

        var folder = files.AssetFolder( value.AssetsDir );
        var owned = IsOwned( folder, value.Session.Info.Id );
        if ( !owned )
        {
            if ( !allowMissingImages || !IsReadable( folder ) )
            {
                return new( null, LoadError.UnsafeAssetsDirectory );
            }

            folder = FolderToRead( folder );
        }

        var valid = new Dictionary<AssetId, bool>( );
        var missing = new HashSet<AssetId>( );

        bool Available( Scene scene )
        {
            foreach ( var id in kinds.ImagesOf( scene ) )
            {
                if ( !valid.TryGetValue( id, out var exists ) )
                {
                    valid[id] = exists = value.Session.Document.Assets.TryGetValue( id, out var info ) && ValidAsset( folder, info );
                }

                if ( !exists )
                {
                    var pathToAsset = Path.Combine( folder, id.Sha256Hex );
                    if ( allowMissingImages && !NativeFiles.Exists( pathToAsset ) && !Directory.Exists( pathToAsset ) )
                    {
                        missing.Add( id );

                        continue;
                    }

                    return false;
                }
            }

            return true;
        }

        if ( value
            .Session.Document.AllScenes( )
            .Any( scene => !Available( scene ) ) )
        {
            return new( null, LoadError.MissingAsset );
        }

        var histories = value.Session.Histories.ToBuilder( );
        var warnings = loaded.HistoryWarnings.ToBuilder( );

        ImmutableArray<HistoryStep> Trim( ImmutableArray<HistoryStep> steps, SceneId id )
        {
            for ( var i = steps.Length - 1; i >= 0; i-- )
            {
                if ( !Available( steps[i].Before ) || !Available( steps[i].After ) )
                {
                    warnings.Add( new( id, "History truncated at missing asset" ) );

                    return steps
                        .Skip( i + 1 )
                        .ToImmutableArray( );
                }
            }

            return steps;
        }

        foreach ( var (id, history) in value.Session.Histories )
        {
            histories[id] = new( Trim( history.Undo, id ), Trim( history.Redo, id ) );
        }

        return loaded with
        {
            Value = value with
            {
                Session = value.Session with { Histories = histories.ToImmutable( ) },
                AssetBytes = CountBytes( folder, value.Session.Info.Id ),
                ReplacementId = owned || CanRecreate( value.AssetsDir ) ? null : Guid.CreateVersion7( ),
                MissingAssets = missing.ToImmutableHashSet( ),
                RetainedAssets = Reachable( value.Session with { Histories = histories.ToImmutable( ) } )
                    .Where( id => !missing.Contains( id ) )
                    .ToImmutableDictionary( id => id, id => _verified[Path.Combine( folder, id.Sha256Hex )] )
            },
            HistoryWarnings = warnings.ToImmutable( ),
            MissingImages = missing.ToImmutableArray( )
        };
    }

    /// <summary>
    /// Whether images may be read from a folder that is not the session's: a real one, or none at all, where every image counts as missing. The
    /// size and hash of each image are checked, so whose folder it is does not matter to a reader. Saving and collecting ask for ownership.
    /// </summary>
    private static bool IsReadable( string folder ) => !NativeFiles.Exists( folder ) || NativeFiles.IsDirectory( folder );

    /// <summary>The folder the root names, or the one named after the root when only that is there, as after both were renamed.</summary>
    private string FolderToRead( string named )
    {
        var renamed = files.AssetFolder( files.DefaultAssetsDir );

        return !NativeFiles.Exists( named ) && NativeFiles.IsDirectory( renamed ) ? renamed : named;
    }

    /// <summary>
    /// Whether a save can make the missing folder again as this session's own: the one named after this root, which no other root uses. When
    /// the user puts the lost folder back, its marker still fits.
    /// </summary>
    private bool CanRecreate( string assetsDir ) => assetsDir == files.DefaultAssetsDir && !NativeFiles.Exists( files.AssetFolder( assetsDir ) );

    private bool ValidAsset( string folder, AssetInfo asset ) => VerifiedAsset( Path.Combine( folder, asset.Id.Sha256Hex ), asset ) is not null;

    private RetainedAsset? VerifiedAsset( string path, AssetInfo info )
    {
        if ( _verified.TryGetValue( path, out var cached ) && cached.Id == info.Id && cached.Identity?.Size == ( ulong ) info.Bytes && cached.Matches( path ) )
        {
            return cached;
        }

        if ( _verified.Remove( path, out var removed ) )
        {
            removed.Dispose( );
        }

        if ( !NativeFiles.IsRegularFile( path ) )
        {
            return null;
        }

        var asset = RetainedAsset.Open( path, info );
        if ( asset is not null )
        {
            CacheVerified( path, asset );
        }

        return asset;
    }

    private void CacheVerified( string path, RetainedAsset asset )
    {
        if ( _verified.Remove( path, out var previous ) )
        {
            previous.Dispose( );
        }

        if ( _verified.Count >= ImageSceneEdits.MaximumRetainedAssets )
        {
            var oldest = _verified.Keys.First( );
            _verified.Remove( oldest, out var retired );
            retired!.Dispose( );
        }

        _verified.Add( path, asset );
    }
}
