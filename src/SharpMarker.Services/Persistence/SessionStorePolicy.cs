using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;

namespace SharpMarker.Services.Persistence;

/// <summary>
/// What a save writes: the pages' undo history, the rotation backup, compression and the largest file. Loading admits files written
/// under any policy, keeping every shape and offering an informative notice when the opened page exceeds the addition limit.
/// </summary>
public sealed record SessionStorePolicy
{
    private const long BytesPerKibibyte = 1024;

    private const long BytesPerMebibyte = 1024 * 1024;

    /// <summary>What saving did before these settings existed: history, one backup, no compression and the root limit.</summary>
    public static SessionStorePolicy Default { get; } = new( );

    /// <summary>Publishes a recovery snapshot whose board and history policies have already been applied.</summary>
    public static SessionStorePolicy RecoveryCheckpoint { get; } = Default with
    {
        PreserveCheckpointPages = true,
        KeepBackup = false,
        MaximumPersistedUndoDepth = DrawingDefaultLimits.MaximumUndoLimit
    };

    public bool PersistHistory { get; init; } = true;

    public int MaximumShapesPerPage { get; init; } = SessionLimits.DefaultMaxShapesPerPage;

    public int MaximumPersistedUndoDepth { get; init; } = DrawingDefaultLimits.DefaultUndoLimit;

    public bool KeepBackup { get; init; } = true;

    public SessionCompression Compression { get; init; } = SessionCompression.Off;

    public long CompressionThresholdBytes { get; init; } = SessionLimits.DefaultAutoCompressThresholdKb * BytesPerKibibyte;

    public long MaximumFileBytes { get; init; } = StorageLimits.SessionRootBytes;

    internal bool PreserveCheckpointPages { get; init; }

    public static SessionStorePolicy From( AppConfig config ) => From( config.Session, config.Drawing.UndoLimit );

    public static SessionStorePolicy From( SessionConfig config, int runtimeUndoLimit = DrawingDefaultLimits.DefaultUndoLimit ) => new( )
    {
        PersistHistory = config.PersistHistory,
        MaximumShapesPerPage = config.MaxShapesPerPage,
        MaximumPersistedUndoDepth = Math.Min( config.MaxPersistedUndoDepth ?? runtimeUndoLimit, runtimeUndoLimit ),
        KeepBackup = config.BackupRetention > 0,
        Compression = config.Compress,
        CompressionThresholdBytes = config.AutoCompressThresholdKb * BytesPerKibibyte,
        MaximumFileBytes = Math.Min( config.MaxFileSizeMb * BytesPerMebibyte, StorageLimits.SessionRootBytes )
    };

    /// <summary>Keeps the undo and redo steps nearest the current page, according to this policy.</summary>
    public Session LimitHistory( Session session )
    {
        var depth = PersistHistory ? MaximumPersistedUndoDepth : 0;
        var histories = session.Histories.ToBuilder( );
        var changed = false;
        foreach ( var (id, history) in session.Histories )
        {
            if ( history.Undo.Length <= depth && history.Redo.Length <= depth )
            {
                continue;
            }

            histories[id] = new( [.. history.Undo.TakeLast( depth )], [.. history.Redo.TakeLast( depth )] );
            changed = true;
        }

        return changed ? session with { Histories = histories.ToImmutable( ) } : session;
    }
}
