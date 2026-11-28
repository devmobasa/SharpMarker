namespace SharpMarker.Services.Persistence;

/// <summary>What a session's saved files hold, as both the overlay's Session info and <c>--session-info</c> report it.</summary>
public enum SavedSessionState
{
    /// <summary>Neither the root nor its backup exists.</summary>
    NoFile,

    /// <summary>The root is readable; the summary is the newer of it and its backup.</summary>
    Saved,

    /// <summary>The root is missing or unreadable and the backup is readable, so the summary is the backup's.</summary>
    BackupOnly,

    /// <summary>A root or backup exists, but neither can be read.</summary>
    Unreadable
}

/// <summary>
/// A session's saved files read without locks, recovery or writes, classified once for every report. The summary is the root startup would
/// open: the newer of the readable root and backup. Missing images are images it references whose files are not in its image folder.
/// </summary>
public sealed record SessionInspection( SavedSessionState State, LoadResult Primary, LoadResult Backup ) : IDisposable
{
    public long? PrimaryBytes { get; init; }

    public long? BackupBytes { get; init; }

    /// <summary>Whether the summary is the backup's, which is newer than the root or the only readable one.</summary>
    public bool FromBackup { get; init; }

    /// <summary>Null when the image folder could not be inspected.</summary>
    public int? MissingImages { get; init; } = 0;

    /// <summary>Null when the image folder could not be inspected.</summary>
    public long? ImageBytes { get; init; } = 0;

    public StoredSession? Summary => FromBackup ? Backup.Value : Primary.Value;

    /// <summary>Why nothing could be read: the root's error unless it is missing, else the backup's.</summary>
    public LoadError? Error
    {
        get
        {
            if ( State != SavedSessionState.Unreadable )
            {
                return null;
            }

            return Primary.Error is LoadError.NotFound ? Backup.Error : Primary.Error;
        }
    }

    public void Dispose( )
    {
        Primary.Value?.Dispose( );
        Backup.Value?.Dispose( );
    }
}
