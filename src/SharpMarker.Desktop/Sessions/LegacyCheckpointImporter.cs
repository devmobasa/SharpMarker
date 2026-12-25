using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop;

internal enum LegacyCheckpointImportStatus
{
    None,
    Imported,
    Skipped,
    Failed
}

internal sealed record LegacyCheckpointImportResult( LegacyCheckpointImportStatus Status )
{
    internal CatalogueEntry? Entry { get; init; }

    internal string? Error { get; init; }

    internal Exception? Cause { get; init; }

    internal bool UsedBackup { get; init; }

    internal bool DiscardedDefault { get; init; }

    internal static LegacyCheckpointImportResult None { get; } = new( LegacyCheckpointImportStatus.None );
}

/// <summary>
/// One-time migrator that reads legacy v1 recovery checkpoints (<c>recovery.json</c> and <c>recovery.backup.json</c>),
/// imports unsaved non-discarded drawings (with ink, images, and undo history) into Recent sessions, and renames the
/// original checkpoint pair to <c>*.imported</c> only after the import is durably saved and catalogued.
/// </summary>
internal sealed class LegacyCheckpointImporter
{
    internal const string PrimaryFile = "recovery.json";

    internal const string BackupFile = "recovery.backup.json";

    internal const string LockFile = "recovery.lock";

    internal const string ImportedSuffix = ".imported";

    private const string CheckpointsDirectory = "recovery-sessions";

    private const string RecoverySourceAssets = "recovery-source.assets";

    private const string Separator = "-";

    private const int ArchiveIdentityBytes = 24;

    private const int RevisionOffset = 16;

    private const int GuidBytes = 16;

    internal static LegacyCheckpointImportResult Import(
        string root,
        AppPaths? paths = null,
        FileOperations? files = null,
        TimeProvider? time = null )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace( root );

        if ( !Directory.Exists( root ) )
        {
            return LegacyCheckpointImportResult.None;
        }

        string canonical;
        try
        {
            canonical = NativeFiles.ResolvePath( root );
        }
        catch ( Exception error ) when ( IsAccessError( error ) )
        {
            return Failure( $"Legacy recovery folder could not be accessed: {error.Message}", error );
        }

        if ( !HasCheckpointFiles( canonical ) )
        {
            return LegacyCheckpointImportResult.None;
        }

        var profilePaths = paths ?? AppPaths.ForProfile( canonical );
        var fileOps = files ?? FileOperations.Durable;

        return ImportWithLock( canonical, profilePaths, fileOps, time );
    }

    private static LegacyCheckpointImportResult ImportWithLock(
        string canonical,
        AppPaths paths,
        FileOperations files,
        TimeProvider? time )
    {
        using var directoryPin = TryPinDirectory( canonical, out var pinError );
        if ( pinError is not null )
        {
            return Failure( $"Legacy recovery folder could not be opened: {pinError.Message}", pinError );
        }

        using var lease = TryAcquireLock( canonical, out var lockError );
        if ( lease is null )
        {
            var message = lockError is null
                ? "Another instance is using the legacy recovery files."
                : $"Legacy recovery lock could not be acquired: {lockError.Message}";

            return Failure( message, lockError );
        }

        return ImportLocked( canonical, paths, files, time );
    }

    private static LegacyCheckpointImportResult ImportLocked(
        string canonical,
        AppPaths paths,
        FileOperations files,
        TimeProvider? time )
    {
        var existing = ExistingCheckpointFiles( canonical );
        if ( existing.Count == 0 )
        {
            return LegacyCheckpointImportResult.None;
        }

        var primary = ReadCandidate( canonical, PrimaryFile );
        var backup = ReadCandidate( canonical, BackupFile );
        try
        {
            var chosen = SelectNewest( primary, backup );
            if ( chosen is null )
            {
                var cause = primary.Error ?? backup.Error;
                var detail = cause?.Message ?? "Both legacy recovery files could not be read.";

                return Failure( $"Legacy recovery checkpoint could not be imported: {detail}", cause );
            }

            var usedBackup = ReferenceEquals( chosen, backup ) && primary.Exists;
            var discardedDefault = chosen.Snapshot!.Discarded &&
                (chosen.Snapshot.IsDefault == true || chosen.Snapshot.IsDefault is null && string.IsNullOrWhiteSpace( chosen.Snapshot.FilePath ));
            CatalogueEntry? entry = null;
            var status = LegacyCheckpointImportStatus.Skipped;

            if ( ShouldImport( chosen.Snapshot! ) )
            {
                var archiveResult = ArchiveCheckpoint( chosen.Snapshot!, chosen.Retained, paths, files, time );
                if ( archiveResult.Entry is null )
                {
                    return archiveResult;
                }

                entry = archiveResult.Entry;
                status = LegacyCheckpointImportStatus.Imported;
            }

            primary.Dispose( );
            backup.Dispose( );

            var renameFailure = RenameImportedFiles( existing, files );
            if ( renameFailure is not null )
            {
                return renameFailure with { Entry = entry };
            }

            return new( status ) { Entry = entry, UsedBackup = usedBackup, DiscardedDefault = discardedDefault };
        }
        finally
        {
            primary.Dispose( );
            backup.Dispose( );
        }
    }

    private static LegacyCheckpointImportResult ArchiveCheckpoint(
        PreviewRecoverySnapshot snapshot,
        StoredSession? retained,
        AppPaths paths,
        FileOperations files,
        TimeProvider? time )
    {
        try
        {
            files.CreatePrivateDirectory( paths.SessionsDirectory );
            var archiveId = CheckpointArchiveIdentity( snapshot );
            var destination = ArchivePath( snapshot, paths, archiveId );
            using var existing = Exists( destination ) ? ReadExistingArchive( destination, archiveId ) : null;
            using var captured = CaptureSnapshot( snapshot, retained );
            var result = existing is null
                ? new SessionOperations( files: files, time: time ).ArchiveRecovery( captured, destination, archiveId )
                : null;

            using var published = result?.Active?.Value;
            var archived = published ?? existing;
            if ( result is { Success: false } || archived is null )
            {
                var detail = result?.Error?.ToString( ) ?? result?.SaveError?.ToString( ) ?? "Unknown save failure.";
                var cause = result?.Failure?.Exception;

                return Failure( $"Legacy recovery checkpoint could not be saved: {detail}", cause );
            }

            var info = archived.Session.Info;
            var entry = new CatalogueEntry( info.Id, info.Name, destination, info.CreatedUtc, null, archived.SavedAtUtc );
            var recorded = new SessionCatalogue( paths.Catalogue, files ).Record( entry );
            if ( !recorded.Success )
            {
                return Failure( $"Legacy recovery checkpoint could not be added to Recent sessions: {recorded.Error}." );
            }

            return new( LegacyCheckpointImportStatus.Imported ) { Entry = entry };
        }
        catch ( Exception error ) when ( IsAccessError( error ) || error is InvalidDataException or InvalidOperationException )
        {
            return Failure( $"Legacy recovery checkpoint could not be imported: {error.Message}", error );
        }
    }

    private static LegacyCheckpointImportResult? RenameImportedFiles( List<string> existing, FileOperations files )
    {
        try
        {
            foreach ( var source in existing )
            {
                if ( !Exists( source ) )
                {
                    continue;
                }

                var destination = FreeImportedPath( source );
                files.Move( source, destination, false );
            }

            return null;
        }
        catch ( Exception error ) when ( IsAccessError( error ) )
        {
            return Failure( $"Legacy recovery files could not be marked as imported: {error.Message}", error );
        }
    }

    private static string FreeImportedPath( string source )
    {
        var basePath = source + ImportedSuffix;
        if ( !Exists( basePath ) )
        {
            return basePath;
        }

        for ( var number = 2; ; number++ )
        {
            var candidate = FormattableString.Invariant( $"{basePath}-{number}" );
            if ( !Exists( candidate ) )
            {
                return candidate;
            }
        }
    }

    private static Candidate ReadCandidate( string canonical, string fileName )
    {
        var path = Path.Combine( canonical, fileName );
        if ( !Exists( path ) )
        {
            return new( exists: false, snapshot: null, retained: null, error: null );
        }

        StoredSession? retained = null;
        try
        {
            var bytes = ReadMetadata( path );
            var snapshot = PreviewRecoveryCodec.Decode( bytes );
            if ( !snapshot.Drawing.Document.Assets.IsEmpty )
            {
                retained = ReadRecoveryAssets( canonical, snapshot );
            }

            return new( exists: true, snapshot: snapshot, retained: retained, error: null );
        }
        catch ( Exception error ) when ( IsDamagedOrUnreadable( error ) )
        {
            retained?.Dispose( );

            return new( exists: true, snapshot: null, retained: null, error: error );
        }
    }

    private static StoredSession ReadRecoveryAssets( string canonical, PreviewRecoverySnapshot snapshot )
    {
        var directory = Path.Combine( canonical, CheckpointsDirectory );
        using var windowsDirectory = OperatingSystem.IsWindows( ) ? NativeFiles.OpenDirectory( directory ) : null;
        var checkpointPath = CheckpointPath( directory, snapshot );
        using var store = new SessionStore( checkpointPath );
        var loaded = store.Load( allowMissingImages: true );
        var value = loaded.Value;
        if ( !loaded.Success || value is null || value.Session.Info.Id != snapshot.Drawing.Info.Id || !HasRecoveryAssets( snapshot, value ) )
        {
            value?.Dispose( );

            throw new InvalidDataException( "Recovery images are missing or invalid." );
        }

        return value;
    }

    private static bool HasRecoveryAssets( PreviewRecoverySnapshot snapshot, StoredSession stored )
    {
        var required = ImageSceneEdits.ReferencedAssets( snapshot.Drawing, KindCatalog.Create( ) );

        return required.All( id => stored.RetainedAssets.ContainsKey( id ) || stored.MissingAssets.Contains( id ) );
    }

    private static string CheckpointPath( string directory, PreviewRecoverySnapshot snapshot )
    {
        var identity = snapshot.Drawing.Info.Id.ToString( GuidFormats.Compact );
        var revision = snapshot.Revision.ToString( CultureInfo.InvariantCulture );

        return Path.Combine( directory, identity + Separator + revision + "." + PreviewSessionFileNames.Extension );
    }

    private static string ArchivePath( PreviewRecoverySnapshot snapshot, AppPaths paths, Guid archiveId )
    {
        var baseName = Path.GetFileName( snapshot.FilePath );
        if ( string.IsNullOrWhiteSpace( baseName ) )
        {
            baseName = Path.GetFileName( paths.DefaultSession );
        }

        var stem = Path.GetFileNameWithoutExtension( baseName );
        if ( string.IsNullOrWhiteSpace( stem ) )
        {
            stem = Path.GetFileNameWithoutExtension( paths.DefaultSession );
        }

        var target = Path.Combine( paths.SessionsDirectory, $"{stem}.{PreviewSessionFileNames.Extension}" );

        return SessionClearing.RecoveryPath( target, archiveId );
    }

    private static Guid CheckpointArchiveIdentity( PreviewRecoverySnapshot snapshot )
    {
        Span<byte> identity = stackalloc byte[ArchiveIdentityBytes];
        snapshot.Drawing.Info.Id.TryWriteBytes( identity );
        BinaryPrimitives.WriteInt64LittleEndian( identity[RevisionOffset..], snapshot.Revision );

        return new Guid( SHA256.HashData( identity ).AsSpan( 0, GuidBytes ) );
    }

    private static StoredSession CaptureSnapshot( PreviewRecoverySnapshot snapshot, StoredSession? retained )
    {
        if ( retained is not null )
        {
            return retained with { Session = snapshot.Drawing };
        }

        return new( snapshot.Drawing, 0, RecoverySourceAssets, DateTimeOffset.MinValue );
    }

    private static StoredSession ReadExistingArchive( string path, Guid id )
    {
        using var store = new SessionStore( path );
        var inspected = store.ReadVerified( );
        var value = inspected.Value;
        if ( inspected.Success && value is { Revision: 1 } && value.Session.Info.Id == id )
        {
            return value;
        }

        value?.Dispose( );

        throw new IOException( "The existing recovery import file is unavailable or does not match the checkpoint." );
    }

    private static Candidate? SelectNewest( Candidate primary, Candidate backup )
    {
        if ( primary.Snapshot is null )
        {
            return backup.Snapshot is null ? null : backup;
        }

        if ( backup.Snapshot is not null && backup.Snapshot.Revision > primary.Snapshot.Revision )
        {
            return backup;
        }

        return primary;
    }

    private static bool ShouldImport( PreviewRecoverySnapshot snapshot ) => snapshot.HasChanges && !snapshot.Discarded;

    private static bool HasCheckpointFiles( string canonical ) =>
        Exists( Path.Combine( canonical, PrimaryFile ) ) || Exists( Path.Combine( canonical, BackupFile ) );

    private static List<string> ExistingCheckpointFiles( string canonical )
    {
        var existing = new List<string>( );
        var backup = Path.Combine( canonical, BackupFile );
        if ( Exists( backup ) )
        {
            existing.Add( backup );
        }

        var primary = Path.Combine( canonical, PrimaryFile );
        if ( Exists( primary ) )
        {
            existing.Add( primary );
        }

        return existing;
    }

    private static IDisposable? TryPinDirectory( string canonical, out Exception? error )
    {
        error = null;
        if ( !OperatingSystem.IsWindows( ) )
        {
            return null;
        }

        try
        {
            return NativeFiles.OpenDirectory( canonical );
        }
        catch ( Exception ex ) when ( IsAccessError( ex ) )
        {
            error = ex;

            return null;
        }
    }

    private static IDisposable? TryAcquireLock( string canonical, out Exception? error )
    {
        error = null;
        var lockPath = Path.Combine( canonical, LockFile );
        try
        {
            if ( OperatingSystem.IsWindows( ) )
            {
                return NativeFiles.TryLock( lockPath );
            }

            return new FileStream( lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None );
        }
        catch ( Exception ex ) when ( IsAccessError( ex ) )
        {
            error = ex;

            return null;
        }
    }

    private static bool Exists( string path ) => OperatingSystem.IsWindows( ) ? NativeFiles.Exists( path ) : File.Exists( path );

    private static byte[] ReadMetadata( string path ) => OperatingSystem.IsWindows( )
        ? NativeFiles.ReadRegular( path, PreviewRecoveryCodec.MaximumFileBytes )
        : PreviewFileIO.ReadBounded( path, PreviewRecoveryCodec.MaximumFileBytes );

    private static bool IsDamagedOrUnreadable( Exception error ) =>
        error is InvalidDataException or JsonException or ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException;

    private static bool IsAccessError( Exception error ) => error is IOException or UnauthorizedAccessException or ArgumentException;

    private static LegacyCheckpointImportResult Failure( string message, Exception? cause = null ) =>
        new( LegacyCheckpointImportStatus.Failed ) { Error = message, Cause = cause };

    private sealed class Candidate( bool exists, PreviewRecoverySnapshot? snapshot, StoredSession? retained, Exception? error ) : IDisposable
    {
        private StoredSession? _retained = retained;

        internal bool Exists { get; } = exists;

        internal PreviewRecoverySnapshot? Snapshot { get; } = snapshot;

        internal StoredSession? Retained => _retained;

        internal Exception? Error { get; } = error;

        public void Dispose( )
        {
            _retained?.Dispose( );
            _retained = null;
        }
    }
}
