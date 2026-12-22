using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>Owner-thread notices for configuration, persistence, updates and daemon actions.</summary>
public abstract partial class AppNoticesText
{

    public abstract string TrayBusy { get; }

    public abstract string OperationBusy { get; }

    public abstract string OperationBlocked( string operation );

    public abstract string UpdateSettingsInvalid { get; }

    public abstract string UpdateAlreadyChecking { get; }

    public abstract string UpdateChecking { get; }

    public abstract string UpdateTitle { get; }

    public abstract string InstalledRelease( string version );

    public abstract string ConfigurationSessionUnreadable { get; }

    public abstract string ConfigurationInvalidValues { get; }

    public abstract string StyleSaved { get; }

    public abstract string StyleConflict { get; }

    public abstract string MissingImageObject { get; }

    public abstract string MissingPageImage { get; }

    public abstract string SessionCreated { get; }

    public abstract string SessionOpened { get; }

    public abstract string RecentSessionRemoved { get; }

    public abstract string ConfigurationNotApplied( string detail );

    public abstract string ConfigurationNotRead( string detail );

    public abstract string UpdateDisabled( string environmentName );

    public abstract string StyleRestoreFailed( string error );

    public abstract string StyleReloadFailed( string error );

    public abstract string StyleConflictUnreadable( string error );

    public abstract string SettingsSaveFailed( string name, string error );

    public abstract string SessionSavedAs( string? name );

    public abstract string SessionRenamed( string? name );

    public abstract string SanitizedCopySaved( string? file, string? visualWarning );

    public abstract string SessionFailed( string reason );

    public abstract string SessionNotOpened( string error );

    public abstract string NoticeAndWarning( string notice, string warning );

    public abstract string RecentSessionMissing( string name );

    public abstract string SessionConflictCopy( string notice, string copy );

    public abstract string SessionDeferredCleanup( string notice );

    public abstract string SessionConflictDeferredCleanup( string notice, string copy );

    public abstract string VisualOnlyWarning( string modes );

    public abstract string ImportImageFailed( string error );

    public abstract string OpenSessionFailed( string error );

    public abstract string AnnotatedCaptureUnavailable( string reason );

    public abstract string RestoredAnnotations( int count );

    public abstract string PreferredOutputMissing( string name );
}

public sealed partial class EnglishAppNoticesText : AppNoticesText
{
    private readonly string _operationBlocked;

    private readonly string _recentSessionMissing;

    private readonly string _sessionConflictCopy;

    private readonly string _sessionDeferredCleanup;

    private readonly string _sessionConflictDeferredCleanup;

    private readonly string _visualOnlyWarning;

    private readonly string _configurationNotApplied;

    private readonly string _configurationNotRead;

    private readonly string _updateDisabled;

    private readonly string _installedRelease;

    private readonly string _styleRestoreFailed;

    private readonly string _styleReloadFailed;

    private readonly string _styleConflictUnreadable;

    private readonly string _settingsSaveFailed;

    private readonly string _sessionSavedAs;

    private readonly string _sessionRenamed;

    private readonly string _sanitizedCopySaved;

    private readonly string _sessionFailed;

    private readonly string _sessionNotOpened;

    private readonly string _noticeAndWarning;

    private readonly string _importImageFailed;

    private readonly string _openSessionFailed;

    private readonly string _annotatedCaptureUnavailable;

    private readonly string _restoredAnnotationsOne;

    private readonly string _restoredAnnotationsMany;

    private readonly string _preferredOutputMissing;

    public EnglishAppNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        InitializeDebugInfo( transform );
        _recentSessionMissing = transform( "{0} · missing" );
        _sessionConflictCopy = transform( "{0} · original preserved; changes saved as {1}" );
        _sessionDeferredCleanup = transform( "{0} · cleanup or recent-list update deferred" );
        _sessionConflictDeferredCleanup = transform( "{0} · original preserved; changes saved as {1} · cleanup or recent-list update deferred" );
        _visualOnlyWarning = transform( " · visual only: {0}" );
        TrayBusy = transform( "Finish the current interaction before using the tray" );
        OperationBusy = transform( "Finish the current operation first" );
        _operationBlocked = transform( "Finish the current operation first: {0}" );
        UpdateSettingsInvalid = transform( "Update check skipped: fix the update settings first" );
        UpdateAlreadyChecking = transform( "Already checking for updates" );
        UpdateChecking = transform( "Checking for updates…" );
        UpdateTitle = transform( "Wayscriber updates" );
        ConfigurationSessionUnreadable = transform( "Configuration not applied: session settings could not be read · keeping previous settings" );
        ConfigurationInvalidValues = transform( "Configuration has invalid values; valid settings were applied." );
        StyleSaved = transform( "Style library saved" );
        StyleConflict = transform( "Presets were changed in Settings; your last preset change was not saved." );
        MissingImageObject = transform( "An image object is missing. Restore its asset file, then choose Retry image." );
        MissingPageImage = transform( "A page image is missing. Restore its asset file, then choose Retry page image." );
        SessionCreated = transform( "Session created" );
        SessionOpened = transform( "Session opened" );
        RecentSessionRemoved = transform( "Recent session removed" );
        _configurationNotApplied = transform( "Configuration not applied: {0} · keeping previous settings" );
        _configurationNotRead = transform( "Configuration not read: {0}" );
        _updateDisabled = transform( "Update check is off for this run ({0}=1)" );
        _installedRelease = transform( "Updated to {0}" );
        _styleRestoreFailed = transform( "Style library could not be restored: {0}" );
        _styleReloadFailed = transform( "Style library not applied: {0} · keeping the current presets" );
        _styleConflictUnreadable = transform(
            "Presets were changed in Settings; your last preset change was not saved. " +
            "The file cannot be read: {0} · keeping the current presets" );
        _settingsSaveFailed = transform( "{0} could not be saved: {1}" );
        _sessionSavedAs = transform( "Session saved as {0}" );
        _sessionRenamed = transform( "Session renamed to {0}" );
        _sanitizedCopySaved = transform( "Sanitized copy saved: {0}{1} · original still holds unredacted pixels" );
        _sessionFailed = transform( "Session operation failed: {0}" );
        _sessionNotOpened = transform( "Session was not opened: {0}" );
        _noticeAndWarning = transform( "{0} · {1}" );
        _importImageFailed = transform( "Import image: {0}" );
        _openSessionFailed = transform( "Open session: {0}" );
        _annotatedCaptureUnavailable = transform( "Annotated capture is unavailable: {0}" );
        _restoredAnnotationsOne = transform( "Restored {0} annotation from last session" );
        _restoredAnnotationsMany = transform( "Restored {0} annotations from last session" );
        _preferredOutputMissing = transform( "Preferred monitor {0} is not connected · opened on another monitor" );
    }


    public override string TrayBusy { get; }

    public override string OperationBusy { get; }

    public override string OperationBlocked( string operation ) => string.Format( CultureInfo.InvariantCulture, _operationBlocked, operation );

    public override string UpdateSettingsInvalid { get; }

    public override string UpdateAlreadyChecking { get; }

    public override string UpdateChecking { get; }

    public override string UpdateTitle { get; }

    public override string ConfigurationSessionUnreadable { get; }

    public override string ConfigurationInvalidValues { get; }

    public override string StyleSaved { get; }

    public override string StyleConflict { get; }

    public override string MissingImageObject { get; }

    public override string MissingPageImage { get; }

    public override string SessionCreated { get; }

    public override string SessionOpened { get; }

    public override string RecentSessionRemoved { get; }

    public override string ConfigurationNotApplied( string detail ) =>
        string.Format( CultureInfo.InvariantCulture, _configurationNotApplied, detail );

    public override string ConfigurationNotRead( string detail ) =>
        string.Format( CultureInfo.InvariantCulture, _configurationNotRead, detail );

    public override string UpdateDisabled( string environmentName ) =>
        string.Format( CultureInfo.InvariantCulture, _updateDisabled, environmentName );

    public override string InstalledRelease( string version ) => string.Format( CultureInfo.InvariantCulture, _installedRelease, version );

    public override string StyleRestoreFailed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _styleRestoreFailed, error );

    public override string StyleReloadFailed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _styleReloadFailed, error );

    public override string StyleConflictUnreadable( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _styleConflictUnreadable, error );

    public override string SettingsSaveFailed( string name, string error ) =>
        string.Format( CultureInfo.InvariantCulture, _settingsSaveFailed, name, error );

    public override string SessionSavedAs( string? name ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionSavedAs, name );

    public override string SessionRenamed( string? name ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionRenamed, name );

    public override string SanitizedCopySaved( string? file, string? visualWarning ) =>
        string.Format( CultureInfo.InvariantCulture, _sanitizedCopySaved, file, visualWarning );

    public override string SessionFailed( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionFailed, reason );

    public override string SessionNotOpened( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionNotOpened, error );

    public override string NoticeAndWarning( string notice, string warning ) =>
        string.Format( CultureInfo.InvariantCulture, _noticeAndWarning, notice, warning );

    public override string ImportImageFailed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _importImageFailed, error );

    public override string OpenSessionFailed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _openSessionFailed, error );

    public override string AnnotatedCaptureUnavailable( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, _annotatedCaptureUnavailable, reason );

    public override string RestoredAnnotations( int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? _restoredAnnotationsOne : _restoredAnnotationsMany, count );

    public override string PreferredOutputMissing( string name ) => string.Format( CultureInfo.InvariantCulture, _preferredOutputMissing, name );

    public override string RecentSessionMissing( string name ) =>
        string.Format( CultureInfo.InvariantCulture, _recentSessionMissing, name );

    public override string SessionConflictCopy( string notice, string copy ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionConflictCopy, notice, copy );

    public override string SessionDeferredCleanup( string notice ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionDeferredCleanup, notice );

    public override string SessionConflictDeferredCleanup( string notice, string copy ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionConflictDeferredCleanup, notice, copy );

    public override string VisualOnlyWarning( string modes ) =>
        string.Format( CultureInfo.InvariantCulture, _visualOnlyWarning, modes );
}
