using System.Collections.Concurrent;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Services.Persistence;

/// <summary>
/// The image folders beside a session root: the owner marker that ties a folder to its session, the cache of images verified against their
/// recorded size and hash, admitting the images a root holds, publishing a save's images, collecting the ones nothing holds, and counting
/// and reclaiming folders. The cache is one store's; the pins are the path's, shared by its stores. Every call that writes, collects or
/// touches the cache runs under the store's gate.
/// </summary>
internal sealed partial class SessionAssetFolder(
    SessionFiles files,
    FileOperations operations,
    ShapeKindRegistry kinds,
    ConcurrentDictionary<HashSet<AssetId>, byte> pins )
{
    /// <summary>An image folder's owner marker: a line record naming the session's id and the root's file name.</summary>
    private static class AssetOwnership
    {
        internal const string Header = "wayscriber.assets";

        internal const int FieldCount = 2;
    }

    /// <summary>The images snapshots pin, which no collection deletes and the cache keeps.</summary>
    private IEnumerable<HashSet<AssetId>> Pins => pins.Keys;

    /// <summary>Every image the session holds, its pages' and its history's, found from each page's remembered images.</summary>
    public HashSet<AssetId> Reachable( Session session ) => ImageSceneEdits.ReferencedAssets( session, kinds );

    public bool IsOwned( string folder, Guid id ) => NativeFiles.IsDirectory( folder ) &&
                                                     NativeFiles.IsRegularFile( SessionFiles.OwnerMarker( folder ) ) &&
                                                     ReadMarker( SessionFiles.OwnerMarker( folder ) ) == Owner( id );

    /// <summary>
    /// Makes <paramref name="folder"/> this session's before a save writes into it: a new folder with its owner marker, or one the marker
    /// already gives to this session. A copy or move into place first reclaims an orphaned default folder; false when one is in the way.
    /// </summary>
    public bool Prepare( string folder, Guid id, bool transfer )
    {
        if ( transfer && !ReclaimOrphan( id ) )
        {
            return false;
        }

        EnsureOwned( folder, id );

        return true;
    }

    /// <summary>
    /// The folder for a root where none was before: <paramref name="assetsDir"/>, unless a cleared session left it for its damaged copies. That
    /// one stays with them, so a session with another id gets a folder of its own.
    /// </summary>
    public string FolderForNew( string assetsDir, Guid id )
    {
        var folder = files.AssetFolder( assetsDir );
        var kept = files.HasDamagedCopies( ) && Directory.Exists( folder ) && !IsOwned( folder, id );

        return kept ? files.OwnAssetsDir( id ) : assetsDir;
    }

    /// <summary>The bytes of the images in a folder this session owns; none for a folder it does not.</summary>
    public long CountBytes( string folder, Guid id )
    {
        if ( !IsOwned( folder, id ) )
        {
            return 0;
        }

        long bytes = 0;
        foreach ( var path in Directory.EnumerateFiles( folder ) )
        {
            var name = Path.GetFileName( path );
            if ( SessionFiles.IsAssetFile( name ) && NativeFiles.Identity( path ) is { } file )
            {
                bytes = checked(bytes + ( long ) file.Size);
            }
        }

        return bytes;
    }

    /// <summary>The images a collection keeps whatever else holds them: <paramref name="written"/> and every image a snapshot pins.</summary>
    public HashSet<AssetId> PinnedWith( IReadOnlySet<AssetId> written )
    {
        var retained = new HashSet<AssetId>( written );
        foreach ( var pin in Pins )
        {
            retained.UnionWith( pin );
        }

        return retained;
    }

    /// <summary>
    /// Deletes unfinished writes and the images <paramref name="retained"/> does not name from the folder. Only a deletion needs the folder
    /// flushed: a file that comes back after a crash is collected again by the next save.
    /// </summary>
    public void Collect( string folder, HashSet<AssetId> retained )
    {
        if ( DeleteUnretained( folder, retained ) )
        {
            operations.FlushDirectory( folder );
        }
    }

    /// <summary>How many images the session holds and its table lists have no file in <paramref name="folder"/>.</summary>
    public int CountMissing( Session session, string folder ) => Reachable( session )
        .Where( session.Document.Assets.ContainsKey )
        .Count( id => !NativeFiles.IsRegularFile( Path.Combine( folder, id.Sha256Hex ) ) );

    /// <summary>The bytes of every regular file in a folder; none when there is no folder.</summary>
    public static long FolderBytes( string folder )
    {
        if ( !Directory.Exists( folder ) )
        {
            return 0;
        }

        return Directory
            .EnumerateFiles( folder )
            .Where( NativeFiles.IsRegularFile )
            .Sum( file => new FileInfo( file ).Length );
    }

    /// <summary>An asset folder's owner marker, or <see langword="null"/> when it is over the journal limit and so cannot be this session's.</summary>
    private static string? ReadMarker( string path )
    {
        try
        {
            return System.Text.Encoding.UTF8.GetString( NativeFiles.ReadRegular( path, StorageLimits.JournalBytes ) );
        }
        catch ( FileTooLargeException )
        {
            return null;
        }
    }

    private string Owner( Guid id ) => LineRecord.Write( AssetOwnership.Header, id.ToString( GuidFormats.Hyphenated ), files.Name );

    private void EnsureOwned( string folder, Guid id )
    {
        if ( Directory.Exists( folder ) )
        {
            if ( !IsOwned( folder, id ) )
            {
                throw new IOException( "Asset folder is not owned by this session." );
            }

            return;
        }

        operations.CreatePrivateDirectory( folder );
        operations.Publish( SessionFiles.OwnerMarker( folder ), System.Text.Encoding.UTF8.GetBytes( Owner( id ) ), replace: false );
        operations.FlushDirectory( files.Directory );
    }

    /// <summary>
    /// Removes the default image folder a copy or move left behind without publishing a root, when its marker names this root and
    /// <paramref name="expectedId"/>, or it has no marker and holds only unfinished markers, and it holds nothing else. Beside damaged copies,
    /// which may need its images, it stays as it is; <see cref="FolderForNew"/> names another one when it is not this session's.
    /// </summary>
    private bool ReclaimOrphan( Guid expectedId )
    {
        var folder = files.AssetFolder( files.DefaultAssetsDir );
        if ( !Directory.Exists( folder ) || files.HasDamagedCopies( ) )
        {
            return true;
        }

        if ( files.RootOrBackupExists( ) || !NativeFiles.IsDirectory( folder ) )
        {
            return false;
        }

        var entries = Directory.GetFiles( folder );
        var ownerPath = SessionFiles.OwnerMarker( folder );
        string? marker = null;
        if ( NativeFiles.IsRegularFile( ownerPath ) )
        {
            // An oversized marker cannot be this session's; the folder is left alone.
            marker = ReadMarker( ownerPath );
            if ( marker is null )
            {
                return false;
            }
        }

        var unpublished = marker is null && entries.All( file => SessionFiles.IsOwnerTemporary( Path.GetFileName( file ) ) );
        if ( (!IsOwnedBy( marker, expectedId ) && !unpublished) || HoldsMoreThanImages( folder, entries ) )
        {
            return false;
        }

        foreach ( var file in Directory.GetFiles( folder ) )
        {
            operations.Delete( file );
        }

        operations.DeleteDirectory( folder );
        operations.FlushDirectory( files.Directory );

        return true;
    }

    /// <summary>Whether an owner marker names this root and the session <paramref name="expectedId"/>, its id in any form a GUID reads.</summary>
    private bool IsOwnedBy( string? marker, Guid expectedId ) =>
        marker is not null &&
        LineRecord.Fields( marker, AssetOwnership.Header, AssetOwnership.FieldCount ) is [var sessionId, var fileName] &&
        Guid.TryParse( sessionId, out var actualId ) &&
        actualId == expectedId &&
        fileName == files.Name;

    /// <summary>Whether an image folder holds a subfolder, or anything but its marker, images and unfinished writes of either.</summary>
    private static bool HoldsMoreThanImages( string folder, string[] entries ) =>
        Directory
            .EnumerateDirectories( folder )
            .Any( ) ||
        entries.Any( file => !NativeFiles.IsRegularFile( file ) || !IsImageFolderFile( Path.GetFileName( file ) ) );

    private static bool IsImageFolderFile( string name ) => SessionFiles.IsOwnerMarker( name ) ||
                                                            SessionFiles.IsOwnerTemporary( name ) ||
                                                            SessionFiles.IsAssetTemporary( name ) ||
                                                            SessionFiles.IsAssetFile( name );

    /// <summary>Deletes unfinished writes and the images nothing retains from the folder, and says whether it deleted any.</summary>
    private bool DeleteUnretained( string folder, HashSet<AssetId> retained )
    {
        var deleted = false;
        foreach ( var path in Directory.GetFiles( folder ) )
        {
            var name = Path.GetFileName( path );
            if ( (SessionFiles.IsAssetTemporary( name ) || SessionFiles.IsOwnerTemporary( name )) && NativeFiles.IsRegularFile( path ) )
            {
                operations.Delete( path );
                deleted = true;

                continue;
            }

            if ( SessionFiles.IsAssetFile( name ) && NativeFiles.IsRegularFile( path ) && !retained.Contains( new AssetId( name ) ) )
            {
                operations.Delete( path );
                deleted = true;
            }
        }

        return deleted;
    }
}
