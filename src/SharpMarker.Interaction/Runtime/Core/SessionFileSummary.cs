namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>What a session's saved files hold, classified as <c>--session-info</c> classifies them.</summary>
public enum SavedFileState
{
    /// <summary>Neither the root nor its backup exists.</summary>
    NoFile,

    /// <summary>The root is readable.</summary>
    Saved,

    /// <summary>The root is missing or unreadable and only the backup can be read.</summary>
    BackupOnly,

    /// <summary>A root or backup exists, but neither can be read.</summary>
    Unreadable
}

/// <summary>
/// The active session's saved files as Info reports them, read without locks, recovery or writes. The counts and times come from the root
/// startup would open; <see cref="Reason"/> says, in the selected language, why the root could not be read.
/// </summary>
public sealed record SessionFileSummary( string Name, long? FileBytes, long? BackupBytes )
{
    public SavedFileState State { get; init; }

    /// <summary>For <see cref="SavedFileState.BackupOnly"/>, whether the root is missing rather than unreadable.</summary>
    public bool RootMissing { get; init; }

    public string Reason { get; init; } = "";

    /// <summary>Images the summary references whose files are absent; null when the image folder could not be inspected.</summary>
    public int? MissingImages { get; init; } = 0;

    public int Boards { get; init; }

    public int Pages { get; init; }

    public int Shapes { get; init; }

    public bool History { get; init; }

    public DateTimeOffset? SavedAtUtc { get; init; }

    public long? ImageBytes { get; init; } = 0;
}
