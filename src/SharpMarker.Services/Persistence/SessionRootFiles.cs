using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Services.Persistence;

/// <summary>
/// A session's root and its backup as files: read and decoded, compressed or not; a root published; the root it replaces kept as the
/// backup; one that does not read set aside; unfinished writes collected; and what each root held remembered by file identity, so a save
/// decodes only a root another writer changed. The remembered facts are the path's, shared by its stores; every call runs under the store's
/// gate. It holds nothing of its own, only the store's references, so it is a value and making a store, as each autosave does, allocates
/// nothing for it.
/// </summary>
internal readonly struct SessionRootFiles(
    SessionFiles files,
    FileOperations operations,
    Dictionary<FileIdentity, RootFacts> remembered,
    Func<byte[], LoadResult> decode,
    ShapeKindRegistry kinds )
{
    /// <summary>The most root files whose facts a path keeps: its root, its backup and the copies set aside beside them.</summary>
    private const int MostKnownRoots = 16;

    /// <summary>Decodes a root file whole, and records what it holds for the saves that follow.</summary>
    public LoadResult Read( string path ) => ReadWithFacts( path ).Read;

    /// <summary>A root file's facts: the recorded ones while it keeps its identity, else from reading it whole once.</summary>
    public RootFacts Facts( string path )
    {
        if ( KnownFacts( path ) is { } known )
        {
            return known;
        }

        var (read, facts) = ReadWithFacts( path );
        read.Value?.Dispose( );

        return facts;
    }

    /// <summary>
    /// Decodes a root, backup or quarantined copy, compressed or not; one over the root limit, on disk or expanded, is refused without
    /// decoding it and stays in place.
    /// </summary>
    public LoadResult Decode( string path )
    {
        try
        {
            return decode( SessionFileCodec.Unpack( NativeFiles.ReadRegular( path, StorageLimits.SessionRootBytes ), path ) );
        }
        catch ( FileTooLargeException )
        {
            return new( null, LoadError.TooLarge );
        }
        catch ( InvalidDataException )
        {
            return new( null, LoadError.InvalidJson );
        }
    }

    /// <summary>The root at the path, unless it is no longer the one <paramref name="state"/> was read from.</summary>
    public byte[]? ReadPublished( StoredSession state )
    {
        var bytes = NativeFiles.ReadRegular( files.Root, StorageLimits.SessionRootBytes );
        using var current = SessionCodec.Decode( SessionFileCodec.Unpack( bytes, files.Root ) ).Value;
        if ( current is null || current.Revision != state.Revision || current.Session.Info.Id != state.Session.Info.Id )
        {
            return null;
        }

        return bytes;
    }

    /// <summary>Publishes the root; the session directory is flushed once, after the backup and the root both have their names.</summary>
    public void Publish( byte[] bytes ) => operations.Publish( files.Root, stream => stream.Write( bytes ), replace: true, flushDirectory: false );

    /// <summary>
    /// Keeps the root now at the path as the backup, when there was a root to replace: a second name for the same file where the filesystem
    /// allows one, else a copy. Either way the backup is complete on disk before it is named; its name becomes durable with the root's, by the
    /// one directory flush after publication. True when the backup is a second name for the file <paramref name="current"/> describes.
    /// </summary>
    public bool BackUp( RootFacts current )
    {
        if ( !current.Success )
        {
            return false;
        }

        var unchanged = current.Identity is { } seen && NativeFiles.Identity( files.Root ) == seen;
        if ( LinkAsBackup( ) )
        {
            return unchanged;
        }

        CopyAsBackup( );

        return false;
    }

    /// <summary>
    /// Keeps the root now at the path, the one just published, as the backup too, whatever the root it replaced was: a second name for
    /// the file where the filesystem allows one, else a copy. Its name becomes durable with the root's, by the one directory flush after
    /// publication.
    /// </summary>
    public void BackUpPublished( )
    {
        if ( !LinkAsBackup( ) )
        {
            CopyAsBackup( );
        }
    }

    /// <summary>Publishes a copy of the root as the backup, complete on disk before it is named.</summary>
    private void CopyAsBackup( )
    {
        var bytes = NativeFiles.ReadRegular( files.Root, StorageLimits.SessionRootBytes );
        operations.Publish( files.Backup, stream => stream.Write( bytes ), replace: true, flushDirectory: false );
    }

    /// <summary>
    /// Sets a root or backup that does not read aside under a damaged-copy name beside it, so its bytes remain, and returns that name.
    /// </summary>
    public string Quarantine( string path )
    {
        var copy = SessionFiles.DamagedCopy( path );
        operations.Move( path, copy, false );
        operations.FlushDirectory( files.Directory );

        return copy;
    }

    /// <summary>Deletes the unfinished writes named after the root.</summary>
    public void CollectTemporaries( )
    {
        foreach ( var file in Directory.GetFiles( files.Directory, files.TemporaryPattern ) )
        {
            if ( files.IsTemporary( Path.GetFileName( file ) ) && NativeFiles.IsRegularFile( file ) )
            {
                operations.Delete( file );
            }
        }
    }

    /// <summary>
    /// Records what a save left beside the path, once every link and rename is done, since each changes a file's identity: the root it wrote,
    /// when it wrote its own encoding, and the root it replaced when the backup is a second name for that file. A backup made from the written
    /// root shares the root's file, so recording the root records it too.
    /// </summary>
    public void RememberPublished( RootFacts written, bool encoded, RootFacts? replaced )
    {
        if ( replaced is not null )
        {
            Remember( files.Backup, replaced );
        }

        if ( encoded )
        {
            Remember( files.Root, written );
        }
    }

    /// <summary>
    /// The image folder the newer of the root and its backup names, read from their envelopes alone, as an inspection would choose it when
    /// both read; none when neither envelope reads.
    /// </summary>
    public string? SavedAssetsDir( )
    {
        var primary = Envelope( files.Root );
        var backup = Envelope( files.Backup );
        var chosen = IsNewer( backup, primary ) ? backup : primary;

        return chosen?.AssetsDir is { } folder && SessionCodec.SafeAssetsDirectory( folder ) ? folder : null;
    }

    /// <summary>Whether the backup's header reads and gives a revision of at most <paramref name="revision"/>, which only its start tells.</summary>
    public bool IsBackupNoNewerThan( long revision ) => Envelope( files.Backup ) is { Revision: { } kept } && kept <= revision;

    private static bool IsNewer( SessionEnvelope? backup, SessionEnvelope? primary ) =>
        backup is { Revision: { } kept } && (primary?.Revision is not { } current || kept > current);

    /// <summary>A root's envelope; none for a missing, unreadable or foreign file, as a failed read leaves the summary to the other root.</summary>
    private static SessionEnvelope? Envelope( string path )
    {
        try
        {
            return NativeFiles.IsRegularFile( path ) ? SessionEnvelope.Read( path ) : null;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException )
        {
            return null;
        }
    }

    /// <summary>Names the root as the backup through a temporary second name; false when the filesystem refuses links.</summary>
    private bool LinkAsBackup( )
    {
        var temporary = FileOperations.TemporaryFor( files.Root );
        try
        {
            if ( !operations.Link( files.Root, temporary ) )
            {
                return false;
            }

            operations.Move( temporary, files.Backup, true );

            return true;
        }
        finally
        {
            if ( NativeFiles.Exists( temporary ) )
            {
                operations.Delete( temporary );
            }
        }
    }

    private RootFacts? KnownFacts( string path ) =>
        NativeFiles.Identity( path ) is { CanTrust: true } identity && remembered.TryGetValue( identity, out var facts ) ? facts : null;

    private (LoadResult Read, RootFacts Facts) ReadWithFacts( string path )
    {
        if ( !NativeFiles.Exists( path ) )
        {
            return (new( null, LoadError.NotFound ), RootFacts.Missing);
        }

        var identity = NativeFiles.Identity( path );
        var read = Decode( path );
        var facts = FactsOf( read );
        if ( identity is { } seen && NativeFiles.Identity( path ) == seen )
        {
            facts = Remember( facts with { Identity = seen } );
        }

        return (read, facts);
    }

    private RootFacts FactsOf( LoadResult read )
    {
        if ( read is not { Success: true, Value: { } value } )
        {
            return RootFacts.Unreadable( read.Error ?? LoadError.InvalidDocument );
        }

        return new( null, value.Revision, value.Session.Info.Id, value.AssetsDir, value.Session.Document.Assets.Keys.ToHashSet( ),
            ImageSceneEdits.ReferencedAssets( value.Session, kinds ) );
    }

    /// <summary>Records <paramref name="facts"/> for the file now at <paramref name="path"/>, which holds exactly what they describe.</summary>
    private RootFacts Remember( string path, RootFacts facts ) =>
        NativeFiles.Identity( path ) is { } identity ? Remember( facts with { Identity = identity } ) : facts;

    private RootFacts Remember( RootFacts facts )
    {
        if ( facts.Identity is not { CanTrust: true } identity )
        {
            return facts;
        }

        if ( remembered.Count >= MostKnownRoots )
        {
            remembered.Clear( );
        }

        remembered[identity] = facts;

        return facts;
    }
}
