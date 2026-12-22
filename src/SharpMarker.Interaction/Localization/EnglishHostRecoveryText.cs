using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed class EnglishHostRecoveryText : HostRecoveryText
{
    private readonly string _willRetry;

    private readonly string _defaultSessionUnavailable;

    private readonly string _defaultSessionUnusable;

    private readonly string _unavailable;

    private readonly string _earlierInRecent;

    private readonly string _earlierKept;

    private readonly string _notSaved;

    private readonly string _earlierArchived;

    public EnglishHostRecoveryText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Ready = transform( "Automatic recovery is ready." );
        ProfileUnavailable = transform( "The Windows profile is unavailable for session files and automatic recovery." );
        Restoring = transform( "Restoring last drawing…" );
        _willRetry = transform( "{0} Automatic recovery will retry." );
        WaitingForSettings = transform( "Waiting for readable Windows settings to identify the default session file." );
        _defaultSessionUnavailable = transform( "The default session file is unavailable. Check the location in Settings. {0}" );
        _defaultSessionUnusable = transform( "Cannot use the default session file. Check its location and permissions. {0}" );
        DefaultSessionOwned = transform( "Another instance owns the default session file. Close it there to continue." );
        _unavailable = transform( "Automatic recovery is unavailable. Save drawing to keep your work. {0}" );
        EarlierWillBeArchived = transform( "An earlier unsaved drawing will be archived before saving new recovery work." );
        Recovered = transform( "Recovered unsaved drawing." );
        ReopenedDrawing = transform( "Reopened last drawing. Choose Draw to show it." );
        ReopenedSession = transform( "Reopened saved session. Choose Draw to show it." );
        _earlierInRecent = transform( "{0} The earlier default drawing is available in Recent sessions as {1}." );
        _earlierKept = transform( "{0} The earlier default drawing remains in recovery. {1}" );
        _notSaved = transform( "Recovery could not be saved. Use Save drawing. {0}" );
        _earlierArchived = transform( "Earlier drawing archived as {0}. New recovery copy saved." );
        CopySaved = transform( "Recovery copy saved automatically. Save drawing updates your named file." );
        SaveWhileBusy = transform( "Could not save the session: finish the open file action or dialog first, then try again." );
        UntitledSession = transform( "Untitled" );
        StoreOwned = transform( "Another instance already owns the recovery files." );
    }

    public override string Ready { get; }

    public override string ProfileUnavailable { get; }

    public override string Restoring { get; }

    public override string WillRetry( string reason ) => string.Format( CultureInfo.InvariantCulture, _willRetry, reason );

    public override string WaitingForSettings { get; }

    public override string DefaultSessionUnavailable( string reason ) => string.Format( CultureInfo.InvariantCulture, _defaultSessionUnavailable, reason );

    public override string DefaultSessionUnusable( string reason ) => string.Format( CultureInfo.InvariantCulture, _defaultSessionUnusable, reason );

    public override string DefaultSessionOwned { get; }

    public override string Unavailable( string reason ) => string.Format( CultureInfo.InvariantCulture, _unavailable, reason );

    public override string EarlierWillBeArchived { get; }

    public override string Recovered { get; }

    public override string ReopenedDrawing { get; }

    public override string ReopenedSession { get; }

    public override string EarlierInRecent( string status, string file ) => string.Format( CultureInfo.InvariantCulture, _earlierInRecent, status, file );

    public override string EarlierKept( string status, string reason ) => string.Format( CultureInfo.InvariantCulture, _earlierKept, status, reason );

    public override string NotSaved( string reason ) => string.Format( CultureInfo.InvariantCulture, _notSaved, reason );

    public override string EarlierArchived( string file ) => string.Format( CultureInfo.InvariantCulture, _earlierArchived, file );

    public override string CopySaved { get; }

    public override string SaveWhileBusy { get; }

    public override string UntitledSession { get; }

    public override string StoreOwned { get; }
}
