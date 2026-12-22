namespace SharpMarker.Interaction.Localization;

/// <summary>What the macOS and Windows hosts say about automatic recovery and the default session file.</summary>
public abstract class HostRecoveryText
{
    public abstract string Ready { get; }

    public abstract string ProfileUnavailable { get; }

    public abstract string Restoring { get; }

    public abstract string WillRetry( string reason );

    public abstract string WaitingForSettings { get; }

    public abstract string DefaultSessionUnavailable( string reason );

    public abstract string DefaultSessionUnusable( string reason );

    public abstract string DefaultSessionOwned { get; }

    public abstract string Unavailable( string reason );

    public abstract string EarlierWillBeArchived { get; }

    public abstract string Recovered { get; }

    public abstract string ReopenedDrawing { get; }

    public abstract string ReopenedSession { get; }

    /// <summary>Adds to <paramref name="status"/> where the archived default drawing can be opened.</summary>
    public abstract string EarlierInRecent( string status, string file );

    /// <summary>Adds to <paramref name="status"/> that the default drawing could not be archived, and why.</summary>
    public abstract string EarlierKept( string status, string reason );

    public abstract string NotSaved( string reason );

    public abstract string EarlierArchived( string file );

    public abstract string CopySaved { get; }

    public abstract string SaveWhileBusy { get; }

    public abstract string UntitledSession { get; }

    public abstract string StoreOwned { get; }
}
