using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewRecoveryStore
{
    private readonly List<StoredSession> _recoveryAssets = [];

    private bool _unknownRecoveryAssets;

    private string CheckpointDirectory => Path.Combine( _root, AssetNames.CheckpointsDirectory );

    private string CheckpointPath( PreviewRecoverySnapshot snapshot )
    {
        var identity = snapshot.Drawing.Info.Id.ToString( GuidFormats.Compact );
        var revision = snapshot.Revision.ToString( CultureInfo.InvariantCulture );

        return Path.Combine( CheckpointDirectory, identity + AssetNames.Separator + revision + "." + PreviewSessionFileNames.Extension );
    }

    private void SaveRecoveryAssets( PreviewRecoverySnapshot snapshot )
    {
        if ( snapshot.Drawing.Document.Assets.IsEmpty )
        {
            return;
        }

        FileOperations.Durable.CreatePrivateDirectory( CheckpointDirectory );
        using var windowsDirectory = OperatingSystem.IsWindows( ) ? NativeFiles.OpenDirectory( CheckpointDirectory ) : null;
        var destination = CheckpointPath( snapshot );
        if ( Exists( destination ) )
        {
            VerifyCheckpointRetry( destination, snapshot );

            return;
        }

        using var source = new SessionStore( Path.Combine( _root, AssetNames.RecoverySourceFile ) );
        using var captured = RecoveryAssetSnapshot( snapshot );
        // Windows metadata and the asset sidecar must publish the same projected pages and histories.
        var policy = OperatingSystem.IsWindows( ) ? SessionStorePolicy.RecoveryCheckpoint : null;
        var result = new SessionOperations( policy: policy )
            .SaveAs( source, captured, destination, snapshot.NewAssets, destinationId: snapshot.Drawing.Info.Id );
        using var saved = result.Active?.Value;
        if ( !result.Success )
        {
            throw new IOException( "Recovery images could not be retained: " + result.Error );
        }
    }

    private static void VerifyCheckpointRetry( string path, PreviewRecoverySnapshot snapshot )
    {
        using var store = new SessionStore( path );
        var loaded = store.ReadVerified( );
        using var value = loaded.Value;
        if ( value is null || !loaded.Success || !IsSameCheckpoint( value, snapshot ) )
        {
            throw new IOException( "The recovery checkpoint destination already contains different or invalid work." );
        }

        FileOperations.Durable.FlushDirectory( Path.GetDirectoryName( path )! );
    }

    private static bool IsSameCheckpoint( StoredSession stored, PreviewRecoverySnapshot snapshot )
    {
        var restored = stored.Session with { Info = snapshot.Drawing.Info };
        var previous = PreviewRecoveryCodec.EncodeDrawing( restored, AssetNames.RecoverySourceAssets, DateTimeOffset.UnixEpoch );
        var current = PreviewRecoveryCodec.EncodeDrawing( snapshot.Drawing, AssetNames.RecoverySourceAssets, DateTimeOffset.UnixEpoch );

        return stored.Session.Info.Id == snapshot.Drawing.Info.Id && previous
            .AsSpan( )
            .SequenceEqual( current );
    }

    private static StoredSession RecoveryAssetSnapshot( PreviewRecoverySnapshot snapshot )
    {
        if ( snapshot.Retained is { } retained )
        {
            return retained with { Session = snapshot.Drawing };
        }

        return new( snapshot.Drawing, 0, AssetNames.RecoverySourceAssets, DateTimeOffset.MinValue );
    }

    private PreviewRecoverySnapshot ReadRecoveryAssets( PreviewRecoverySnapshot snapshot )
    {
        if ( snapshot.Drawing.Document.Assets.IsEmpty )
        {
            return snapshot;
        }

        using var windowsDirectory = OpenRecoveryAssetDirectory( );
        using var store = new SessionStore( CheckpointPath( snapshot ) );
        var loaded = store.Load( allowMissingImages: true );
        using var value = loaded.Value;
        if ( !loaded.Success || value is null || value.Session.Info.Id != snapshot.Drawing.Info.Id ||
             !HasRecoveryAssets( snapshot, value ) )
        {
            _unknownRecoveryAssets = true;

            throw new InvalidDataException( "Recovery images are missing or invalid." );
        }

        var retained = RetainCheckpointAssets( snapshot.Drawing, value );
        _recoveryAssets.Add( retained );

        return snapshot with { Retained = retained };
    }

    private IDisposable? OpenRecoveryAssetDirectory( )
    {
        if ( !OperatingSystem.IsWindows( ) )
        {
            return null;
        }

        try
        {
            return NativeFiles.OpenDirectory( CheckpointDirectory );
        }
        catch ( Exception error ) when ( error is DirectoryNotFoundException or FileNotFoundException )
        {
            throw new InvalidDataException( "The recovery image directory is missing.", error );
        }
    }

    private static bool HasRecoveryAssets( PreviewRecoverySnapshot snapshot, StoredSession stored )
    {
        var required = ImageSceneEdits.ReferencedAssets( snapshot.Drawing, KindCatalog.Create( ) );

        return required.All( id => stored.RetainedAssets.ContainsKey( id ) || stored.MissingAssets.Contains( id ) );
    }

    private void CollectRecoveryAssets( )
    {
        try
        {
            CollectUnusedRecoveryAssets( );
        }
        catch ( Exception error ) when ( OperatingSystem.IsWindows( ) && error is IOException or UnauthorizedAccessException )
        {
            Console.Error.WriteLine( "Recovery image cleanup was deferred: " + error.Message );
        }
    }

    private void CollectUnusedRecoveryAssets( )
    {
        if ( _unknownRecoveryAssets || !NativeFiles.IsDirectory( CheckpointDirectory ) || HasPreservedRecoveryMetadata( ) )
        {
            return;
        }

        using var windowsDirectory = OperatingSystem.IsWindows( ) ? NativeFiles.OpenDirectory( CheckpointDirectory ) : null;
        var retained = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var name in new[] { PrimaryFile, BackupFile } )
        {
            var path = Path.Combine( _root, name );
            if ( !Exists( path ) )
            {
                continue;
            }

            try
            {
                var snapshot = PreviewRecoveryCodec.Decode( ReadMetadata( path ) );
                retained.Add( CheckpointPath( snapshot ) );
            }
            catch ( Exception error ) when ( IsDamagedRecovery( error ) || error is IOException or UnauthorizedAccessException )
            {
                _unknownRecoveryAssets = true;

                return;
            }
        }

        foreach ( var path in Directory.GetFiles( CheckpointDirectory, "*." + PreviewSessionFileNames.Extension ) )
        {
            if ( !retained.Contains( path ) && IsCheckpointRoot( path ) && NativeFiles.IsRegularFile( path ) )
            {
                DeleteCheckpoint( path );
            }
        }
    }

    private static void DeleteCheckpoint( string path )
    {
        // Only this private checkpoint namespace is collected. Unknown files and damaged metadata disable collection.
        using var ownership = SessionStore.TryAcquireOwnership( path );
        if ( ownership is null || VerifiedCheckpointFolder( path ) is not { } assets )
        {
            return;
        }

        using ( var windowsDirectory = OperatingSystem.IsWindows( ) ? NativeFiles.OpenDirectory( assets ) : null )
        {
            var files = CheckpointFiles( assets );
            if ( files is null || OperatingSystem.IsWindows( ) && !FilesCanBeRetired( path, files ) )
            {
                return;
            }

            foreach ( var asset in files )
            {
                File.Delete( asset );
            }
        }

        Directory.Delete( assets );
        File.Delete( path );
        FileOperations.Durable.FlushDirectory( Path.GetDirectoryName( path )! );
    }

    private static string? VerifiedCheckpointFolder( string path )
    {
        // ReadVerified and the store cache both retain image handles. Release them before testing whether the files can be retired.
        using var store = new SessionStore( path );
        var inspected = store.ReadVerified( );
        using var value = inspected.Value;

        return inspected.Success && value is not null && value.AssetsDir == store.DefaultAssetsDir
            ? Path.Combine( Path.GetDirectoryName( path )!, value.AssetsDir )
            : null;
    }

    private static string[]? CheckpointFiles( string path )
    {
        if ( !NativeFiles.IsDirectory( path ) || Directory.GetDirectories( path ).Length != 0 )
        {
            return null;
        }

        var files = Directory.GetFiles( path );

        return files.All( IsCheckpointAsset ) ? files : null;
    }

    private static bool FilesCanBeRetired( string root, string[] files )
    {
        // Keep the root and image folder together while a reader holds either one.
        try
        {
            foreach ( var file in files.Prepend( root ) )
            {
                using var exclusive = File.OpenHandle( file, FileMode.Open, FileAccess.Read, FileShare.None );
            }

            return true;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return false;
        }
    }

    private static bool IsCheckpointAsset( string path )
    {
        var name = Path.GetFileName( path );

        return NativeFiles.IsRegularFile( path ) &&
            (name == global::SharpMarker.Config.PathNames.Owner || name.Length == AssetNames.AssetHashCharacters && name.All( char.IsAsciiHexDigit ));
    }

    private static bool IsCheckpointRoot( string path )
    {
        var stem = Path.GetFileNameWithoutExtension( path );
        var separator = stem.IndexOf( AssetNames.Separator, StringComparison.Ordinal );
        if ( separator != AssetNames.SessionIdCharacters || !Guid.TryParseExact( stem[..separator], GuidFormats.Compact, out _ ) )
        {
            return false;
        }

        return long.TryParse( stem[(separator + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var revision ) && revision >= 0;
    }

    private bool HasPreservedRecoveryMetadata( ) =>
        Directory
            .EnumerateFiles( _root, PrimaryFile + CorruptSuffix + "*" )
            .Any( ) ||
        Directory
            .EnumerateFiles( _root, BackupFile + CorruptSuffix + "*" )
            .Any( );

    private void DisposeRecoveryAssets( )
    {
        foreach ( var retained in _recoveryAssets )
        {
            retained.Dispose( );
        }

        _recoveryAssets.Clear( );
    }

    private static class AssetNames
    {
        internal const string CheckpointsDirectory = "recovery-sessions";

        internal const string RecoverySourceFile = "recovery-source.wayscriber";

        internal const string RecoverySourceAssets = "recovery-source.assets";

        internal const int AssetHashCharacters = 64;

        internal const int SessionIdCharacters = 32;

        internal const string Separator = "-";
    }
}
