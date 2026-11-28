using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;

namespace SharpMarker.Services.Persistence;

public sealed partial class SessionStore
{
    /// <summary>Inspects both saved roots and the summary's images without locks, recovery or writes, and classifies what they hold.</summary>
    public SessionInspection InspectSaved( )
    {
        var primary = Inspect( );
        var backup = Inspect( backup: true );
        var fromBackup = backup.Success && (!primary.Success || backup.Value!.Revision > primary.Value!.Revision);
        var summary = fromBackup ? backup.Value : primary.Value;
        var inspection = new SessionInspection( State( primary, backup, summary ), primary, backup )
        {
            PrimaryBytes = FileBytes( Path ),
            BackupBytes = FileBytes( Files.Backup ),
            FromBackup = fromBackup
        };

        if ( summary is null )
        {
            return inspection;
        }

        var folder = Files.AssetFolder( summary.AssetsDir );
        try
        {
            return inspection with { MissingImages = Assets.CountMissing( summary.Session, folder ), ImageBytes = SessionAssetFolder.FolderBytes( folder ) };
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException )
        {
            return inspection with { MissingImages = null, ImageBytes = null };
        }
    }

    /// <summary>
    /// The image folder the newer of the root and its backup names, read from their envelopes alone, as <see cref="InspectSaved"/> would
    /// choose it when both read; none when neither envelope reads. Lists that show only where the files are need no more.
    /// </summary>
    internal string? SavedAssetsDir( ) => _roots.SavedAssetsDir( );

    private static SavedSessionState State( LoadResult primary, LoadResult backup, StoredSession? summary )
    {
        if ( summary is not null )
        {
            return primary.Success ? SavedSessionState.Saved : SavedSessionState.BackupOnly;
        }

        return primary.Error is LoadError.NotFound && backup.Error is LoadError.NotFound ? SavedSessionState.NoFile : SavedSessionState.Unreadable;
    }

    private static long? FileBytes( string path ) => NativeFiles.IsRegularFile( path ) ? new FileInfo( path ).Length : null;
}
