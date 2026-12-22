using System.Text.Json.Serialization;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config;

/// <summary>Whether a saved session file is gzip-compressed: never, once it passes the size threshold, or always. Written as off, auto and on.</summary>
public enum SessionCompression
{
    [JsonStringEnumMemberName( "off" )] Off,

    [JsonStringEnumMemberName( "auto" )] Auto,

    [JsonStringEnumMemberName( "on" )] On
}

public sealed record SessionConfig
{
    public bool Save { get; init; } = true;

    public bool RestoreOnStart { get; init; } = true;

    public int AutosaveSeconds { get; init; } = SessionLimits.DefaultAutosaveSeconds;

    public string? Path { get; init; }

    /// <summary>How long editing must pause before unsaved work is saved, as Wayscriber's <c>autosave_idle_ms</c>.</summary>
    public int AutosaveIdleMs { get; init; } = SessionLimits.DefaultAutosaveIdleMs;

    /// <summary>
    /// How long a failed save waits before the first retry, as Wayscriber's <c>autosave_failure_backoff_ms</c>; each later wait is twice as long.
    /// </summary>
    public int AutosaveFailureBackoffMs { get; init; } = SessionLimits.DefaultAutosaveFailureBackoffMs;

    /// <summary>Whether each page's undo and redo steps are written, so history survives a restart.</summary>
    public bool PersistHistory { get; init; } = true;

    public int MaxShapesPerPage { get; init; } = SessionLimits.DefaultMaxShapesPerPage;

    /// <summary>Null follows drawing.undoLimit; an explicit depth is bounded by that runtime limit too.</summary>
    public int? MaxPersistedUndoDepth { get; init; }

    /// <summary>Whether a saved session's pen, colours and other tool choices replace the configured defaults when it is loaded.</summary>
    public bool RestoreToolState { get; init; } = true;

    /// <summary>How many rotated <c>.bak</c> copies a save keeps: 1 keeps the root it replaces, 0 writes none.</summary>
    public int BackupRetention { get; init; } = SessionLimits.MaximumBackupRetention;

    public SessionCompression Compress { get; init; } = SessionCompression.Off;

    /// <summary>The size a session file must reach before <see cref="SessionCompression.Auto"/> compresses it.</summary>
    public int AutoCompressThresholdKb { get; init; } = SessionLimits.DefaultAutoCompressThresholdKb;

    /// <summary>The largest session file a save writes; a larger one is refused and the saved file stays as it was.</summary>
    public int MaxFileSizeMb { get; init; } = SessionLimits.MaximumFileSizeMb;

    public SessionConfig Normalize( ) => this with
    {
        AutosaveSeconds = Math.Clamp( AutosaveSeconds, 0, SessionLimits.MaximumAutosaveSeconds ),
        Path = string.IsNullOrWhiteSpace( Path ) ? null : Path.Trim( ),
        AutosaveIdleMs = Math.Clamp( AutosaveIdleMs, SessionLimits.MinimumAutosaveTimingMs, SessionLimits.MaximumAutosaveTimingMs ),
        AutosaveFailureBackoffMs = Math.Clamp( AutosaveFailureBackoffMs, SessionLimits.MinimumAutosaveTimingMs, SessionLimits.MaximumAutosaveTimingMs ),
        BackupRetention = Math.Clamp( BackupRetention, 0, SessionLimits.MaximumBackupRetention ),
        MaxShapesPerPage = Math.Max( SessionLimits.MinimumMaxShapesPerPage, MaxShapesPerPage ),
        MaxPersistedUndoDepth = NormalizedPersistedUndoDepth( ),
        Compress = Enum.IsDefined( Compress ) ? Compress : SessionCompression.Off,
        AutoCompressThresholdKb = Math.Clamp( AutoCompressThresholdKb, 0, SessionLimits.MaximumAutoCompressThresholdKb ),
        MaxFileSizeMb = Math.Clamp( MaxFileSizeMb, SessionLimits.MinimumFileSizeMb, SessionLimits.MaximumFileSizeMb )
    };

    private int? NormalizedPersistedUndoDepth( )
    {
        if ( MaxPersistedUndoDepth is not { } depth )
        {
            return null;
        }

        return Math.Clamp( depth, DrawingDefaultLimits.MinimumUndoLimit, DrawingDefaultLimits.MaximumUndoLimit );
    }
}

public static class SessionLimits
{
    public const int DefaultAutosaveSeconds = 30;

    public const int MaximumAutosaveSeconds = 3600;

    public const int DefaultMaxShapesPerPage = 10_000;

    public const int MinimumMaxShapesPerPage = 1;

    private const int KibibytesPerMebibyte = 1024;

    private const long BytesPerMebibyte = 1024 * 1024;

    public const int DefaultAutosaveIdleMs = 5000;

    public const int DefaultAutosaveFailureBackoffMs = 5000;

    /// <summary>Wayscriber's load-time floor for every autosave timing value.</summary>
    public const int MinimumAutosaveTimingMs = 1000;

    public const int MaximumAutosaveTimingMs = 3_600_000;

    /// <summary>Wayscriber keeps one <c>.bak</c> for any positive retention, so a larger value would promise copies no save writes.</summary>
    public const int MaximumBackupRetention = 1;

    public const int DefaultAutoCompressThresholdKb = 100;

    public const int MaximumAutoCompressThresholdKb = MaximumFileSizeMb * KibibytesPerMebibyte;

    public const int MinimumFileSizeMb = 1;

    /// <summary>The root limit every reader admits, so the default cap keeps what saving allowed before the setting existed.</summary>
    public const int MaximumFileSizeMb = ( int ) (StorageLimits.SessionRootBytes / BytesPerMebibyte);
}
