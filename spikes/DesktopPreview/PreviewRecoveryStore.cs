using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview;

internal sealed record PreviewRecoveryLoad( PreviewRecoverySnapshot? Snapshot, string? Warning );

/// <summary>One writer owns the preview's recovery pair. A completed checkpoint replaces the root after retaining the last valid one.</summary>
internal sealed partial class PreviewRecoveryStore : IAsyncDisposable
{
    private readonly string _root;

    private readonly IDisposable _lease;

    private readonly IDisposable? _profilePin;

    private readonly Action<string, byte[]> _publish;

    private readonly PreviewFailures _failures;

    private readonly SemaphoreSlim _writer = new( 1 );

    private readonly List<string> _invalidFiles = [];

    private long _writtenRevision = -1;

    private bool _loaded;

    private bool _writeBlocked;

    private bool _primaryHoldsLatest;

    private bool _disposed;

    private PreviewRecoverySnapshot? _deferredCheckpoint;

    internal CatalogueEntry? ArchivedCheckpoint { get; private set; }

    internal bool HasWrittenDirtyCheckpoint { get; private set; }

    private PreviewRecoveryStore( string root, IDisposable lease, IDisposable? profilePin, Action<string, byte[]> publish, PreviewFailures? failures )
    {
        _root = root;
        _lease = lease;
        _profilePin = profilePin;
        _publish = publish;
        _failures = failures ?? new( );
    }

    internal static PreviewRecoveryStore Open( string root, Action<string, byte[]>? publish = null, PreviewFailures? failures = null )
    {
        Directory.CreateDirectory( root );
        if ( OperatingSystem.IsWindows( ) )
        {
            // The host admits the profile. Hold its native directory in place for the recovery lease.
            var pin = NativeFiles.OpenDirectory( root );
            try
            {
                var canonical = NativeFiles.ResolvePath( root );
                var owned = NativeFiles.TryLock( Path.Combine( canonical, LockFile ) ) ??
                            throw new WindowsPreviewRecoveryBusyException( );

                return new( canonical, owned, pin, publish ?? Publish, failures );
            }
            catch
            {
                pin.Dispose( );
                throw;
            }
        }

        var lease = new FileStream( Path.Combine( root, LockFile ), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None );

        return new( root, lease, null, publish ?? Publish, failures );
    }

    internal PreviewRecoveryLoad Load( SessionStorePolicy? historyPolicy = null )
    {
        if ( _loaded )
        {
            throw new InvalidOperationException( "Recovery has already been loaded." );
        }

        _loaded = true;
        var warnings = new List<string>( );
        var primary = ReadCandidate( PrimaryFile, warnings );
        var backup = ReadCandidate( BackupFile, warnings );
        var best = Newest( primary, backup );
        if ( best is not null )
        {
            _writtenRevision = best.Revision;
            _primaryHoldsLatest = ReferenceEquals( best, primary );
            if ( primary is null )
            {
                warnings.Add( "Recovered the previous valid copy; the latest recovery file was unavailable." );
            }
        }

        var warning = warnings.Count == 0 ? null : string.Join( " ", warnings );

        return new( PrepareForRestore( best, historyPolicy ), warning );
    }

    internal async Task SaveAsync( PreviewRecoverySnapshot snapshot, bool discardPrevious = false, SessionStorePolicy? historyPolicy = null )
    {
        await _writer
            .WaitAsync( )
            .ConfigureAwait( false );
        try
        {
            ObjectDisposedException.ThrowIf( _disposed, this );
            if ( !_loaded || _writeBlocked )
            {
                throw new IOException( "Recovery is unavailable. Save your drawing to a file." );
            }

            if ( snapshot.Revision <= _writtenRevision )
            {
                return;
            }

            await Task
                .Run( ( ) =>
                {
                    var prepared = PrepareForCheckpoint( snapshot, historyPolicy, out var excludedBoards );
                    SaveCheckpoint( prepared, discardPrevious || excludedBoards );
                } )
                .ConfigureAwait( false );
        }
        finally
        {
            _writer.Release( );
        }
    }

    public async ValueTask DisposeAsync( )
    {
        await _writer
            .WaitAsync( )
            .ConfigureAwait( false );
        try
        {
            if ( !_disposed )
            {
                _disposed = true;
                DisposeRecoveryAssets( );
                _lease.Dispose( );
                _profilePin?.Dispose( );
            }
        }
        finally
        {
            _writer.Release( );
        }
    }

    private void SaveCheckpoint( PreviewRecoverySnapshot snapshot, bool discardPrevious )
    {
        var bytes = PreviewRecoveryCodec.Encode( snapshot );
        if ( bytes.LongLength > PreviewRecoveryCodec.MaximumFileBytes )
        {
            throw new InvalidDataException( $"Recovery exceeds the {PreviewRecoveryCodec.MaximumFileBytes}-byte limit." );
        }

        ArchiveDeferredCheckpoint( );
        PreserveInvalidFiles( );
        SaveRecoveryAssets( snapshot );
        if ( discardPrevious )
        {
            PublishPrimary( snapshot, bytes );
            _publish( Path.Combine( _root, BackupFile ), bytes );
            HasWrittenDirtyCheckpoint = snapshot.HasChanges;
        }
        else
        {
            RetainPreviousCheckpoint( );
            PublishPrimary( snapshot, bytes );
        }

        _primaryHoldsLatest = true;
        _writtenRevision = snapshot.Revision;
        CollectRecoveryAssets( );
    }

    private void PublishPrimary( PreviewRecoverySnapshot snapshot, byte[] bytes )
    {
        _publish( Path.Combine( _root, PrimaryFile ), bytes );
        HasWrittenDirtyCheckpoint |= snapshot.HasChanges;
    }

    internal void DeferCheckpoint( PreviewRecoverySnapshot snapshot ) => _deferredCheckpoint = snapshot.ArchiveSource ?? snapshot;

    /// <summary>Offer an independent copy while leaving the original checkpoint available if its default is selected again.</summary>
    internal async Task<CatalogueEntry?> ArchiveDeferredCheckpointAsync( )
    {
        await _writer.WaitAsync( ).ConfigureAwait( false );
        try
        {
            ObjectDisposedException.ThrowIf( _disposed, this );
            await Task.Run( ( ) => ArchiveDeferredCheckpoint( reuseExisting: true ) ).ConfigureAwait( false );

            return ArchivedCheckpoint;
        }
        finally
        {
            _writer.Release( );
        }
    }

    private void ArchiveDeferredCheckpoint( bool reuseExisting = false )
    {
        if ( _deferredCheckpoint is not { } deferred )
        {
            return;
        }

        var paths = AppPaths.ForProfile( _root );
        Guid? archiveId = reuseExisting ? CheckpointArchiveIdentity( deferred ) : null;
        var path = SessionClearing.RecoveryPath( paths.DefaultSession, archiveId );
        using var captured = RecoveryAssetSnapshot( deferred );
        using var existing = archiveId.HasValue && Exists( path ) ? ReadExistingArchive( path, archiveId.Value ) : null;
        var result = existing is null ? new SessionOperations( ).ArchiveRecovery( captured, path, archiveId ) : null;
        using var published = result?.Active?.Value;
        var archived = published ?? existing;
        if ( result is { Success: false } || archived is null )
        {
            throw new IOException( $"The earlier drawing could not be archived. Its original recovery copy was kept. {result?.Error}" );
        }

        // Only a complete archive lets the new checkpoint replace the old metadata and its image references.
        _deferredCheckpoint = null;
        var info = archived.Session.Info;
        var entry = new CatalogueEntry( info.Id, info.Name, path, info.CreatedUtc, null, archived.SavedAtUtc );
        ArchivedCheckpoint = entry;
        _ = new SessionCatalogue( paths.Catalogue ).Record( entry );
    }

    private static Guid CheckpointArchiveIdentity( PreviewRecoverySnapshot snapshot )
    {
        Span<byte> identity = stackalloc byte[24];
        snapshot.Drawing.Info.Id.TryWriteBytes( identity );
        BinaryPrimitives.WriteInt64LittleEndian( identity[16..], snapshot.Revision );

        return new Guid( SHA256.HashData( identity ).AsSpan( 0, 16 ) );
    }

    private static StoredSession ReadExistingArchive( string path, Guid id )
    {
        using var store = new SessionStore( path );
        var inspected = store.ReadVerified( );
        if ( inspected.Success && inspected.Value is { Revision: 1 } valid && valid.Session.Info.Id == id )
        {
            return valid;
        }

        inspected.Value?.Dispose( );
        throw new IOException( "The earlier drawing archive is unavailable. Its original recovery copy was kept." );
    }

    /// <summary>
    /// Moves the last valid checkpoint to the backup by rename, so each checkpoint writes the drawing once. A crash before the new
    /// primary is published leaves that backup to restore.
    /// </summary>
    private void RetainPreviousCheckpoint( )
    {
        if ( _primaryHoldsLatest )
        {
            Move( Path.Combine( _root, PrimaryFile ), Path.Combine( _root, BackupFile ), replace: true );
            _primaryHoldsLatest = false;
        }
    }

    private PreviewRecoverySnapshot? ReadCandidate( string name, List<string> warnings )
    {
        var path = Path.Combine( _root, name );
        try
        {
            if ( !Exists( path ) )
            {
                return null;
            }

            var snapshot = PreviewRecoveryCodec.Decode( ReadMetadata( path ) );

            return ReadRecoveryAssets( PrepareForCheckpoint( snapshot, null, out _ ) );
        }
        catch ( Exception error ) when ( IsDamagedRecovery( error ) )
        {
            _unknownRecoveryAssets = true;
            _invalidFiles.Add( path );
            warnings.Add( name + " could not be read and will be preserved separately: " + error.Message );

            return null;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            _writeBlocked = true;
            warnings.Add( "Recovery could not be accessed. Save your drawing to a file. " + error.Message );

            return null;
        }
    }

    private void PreserveInvalidFiles( )
    {
        foreach ( var path in _invalidFiles )
        {
            if ( Exists( path ) )
            {
                var preserved = path + CorruptSuffix + Guid.NewGuid( ).ToString( GuidFormats.Compact );
                Move( path, preserved, replace: false );
            }
        }

        _invalidFiles.Clear( );
    }

    private static bool IsDamagedRecovery( Exception error ) =>
        error is InvalidDataException or JsonException or ArgumentException or InvalidOperationException;

    private static PreviewRecoverySnapshot? Newest( PreviewRecoverySnapshot? primary, PreviewRecoverySnapshot? backup )
    {
        if ( primary is null || backup is not null && backup.Revision > primary.Revision )
        {
            return backup;
        }

        return primary;
    }

    private static bool Exists( string path ) => OperatingSystem.IsWindows( ) ? NativeFiles.Exists( path ) : File.Exists( path );

    private static byte[] ReadMetadata( string path ) => OperatingSystem.IsWindows( )
        ? NativeFiles.ReadRegular( path, PreviewRecoveryCodec.MaximumFileBytes )
        : PreviewFileIO.ReadBounded( path, PreviewRecoveryCodec.MaximumFileBytes );

    private static void Move( string source, string destination, bool replace ) => FileOperations.Durable.Move( source, destination, replace );

    private static void Publish( string path, byte[] bytes )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            FileOperations.Durable.Publish( path, bytes );
        }
        else
        {
            PreviewFileIO.Publish( path, bytes );
        }
    }

    internal const string PrimaryFile = "recovery.json";

    internal const string BackupFile = "recovery.backup.json";

    private const string LockFile = "recovery.lock";

    private const string CorruptSuffix = ".corrupt-";
}
