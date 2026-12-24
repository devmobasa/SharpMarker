using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>Owner-thread notices for configuration, persistence, updates and daemon actions.</summary>
public sealed partial class AppNoticesText
{
    public required string TrayBusy { get; init; }

    public required string OperationBusy { get; init; }

    public required string UpdateSettingsInvalid { get; init; }

    public required string UpdateAlreadyChecking { get; init; }

    public required string UpdateChecking { get; init; }

    public required string UpdateTitle { get; init; }

    public required string ConfigurationSessionUnreadable { get; init; }

    public required string ConfigurationInvalidValues { get; init; }

    public required string StyleSaved { get; init; }

    public required string StyleConflict { get; init; }

    public required string MissingImageObject { get; init; }

    public required string MissingPageImage { get; init; }

    public required string SessionCreated { get; init; }

    public required string SessionOpened { get; init; }

    public required string RecentSessionRemoved { get; init; }

    // DebugInfo
    public required string DebugInfoCollecting { get; init; }

    public required string DebugInfoAlreadyCollecting { get; init; }

    public required string DebugInfoCopied { get; init; }

    public required string DebugInfoNotCopied { get; init; }

    // Formats
    public required string OperationBlockedFormat { get; init; }

    public required string InstalledReleaseFormat { get; init; }

    public required string ConfigurationNotAppliedFormat { get; init; }

    public required string ConfigurationNotReadFormat { get; init; }

    public required string UpdateDisabledFormat { get; init; }

    public required string StyleRestoreFailedFormat { get; init; }

    public required string StyleReloadFailedFormat { get; init; }

    public required string StyleConflictUnreadableFormat { get; init; }

    public required string SettingsSaveFailedFormat { get; init; }

    public required string SessionSavedAsFormat { get; init; }

    public required string SessionRenamedFormat { get; init; }

    public required string SanitizedCopySavedFormat { get; init; }

    public required string SessionFailedFormat { get; init; }

    public required string SessionNotOpenedFormat { get; init; }

    public required string NoticeAndWarningFormat { get; init; }

    public required string RecentSessionMissingFormat { get; init; }

    public required string SessionConflictCopyFormat { get; init; }

    public required string SessionDeferredCleanupFormat { get; init; }

    public required string SessionConflictDeferredCleanupFormat { get; init; }

    public required string VisualOnlyWarningFormat { get; init; }

    public required string ImportImageFailedFormat { get; init; }

    public required string OpenSessionFailedFormat { get; init; }

    public required string AnnotatedCaptureUnavailableFormat { get; init; }

    public required string RestoredAnnotationsOneFormat { get; init; }

    public required string RestoredAnnotationsManyFormat { get; init; }

    public required string PreferredOutputMissingFormat { get; init; }

    public string OperationBlocked( string operation ) =>
        string.Format( CultureInfo.InvariantCulture, OperationBlockedFormat, operation );

    public string ConfigurationNotApplied( string detail ) =>
        string.Format( CultureInfo.InvariantCulture, ConfigurationNotAppliedFormat, detail );

    public string ConfigurationNotRead( string detail ) =>
        string.Format( CultureInfo.InvariantCulture, ConfigurationNotReadFormat, detail );

    public string UpdateDisabled( string environmentName ) =>
        string.Format( CultureInfo.InvariantCulture, UpdateDisabledFormat, environmentName );

    public string InstalledRelease( string version ) =>
        string.Format( CultureInfo.InvariantCulture, InstalledReleaseFormat, version );

    public string StyleRestoreFailed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, StyleRestoreFailedFormat, error );

    public string StyleReloadFailed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, StyleReloadFailedFormat, error );

    public string StyleConflictUnreadable( string error ) =>
        string.Format( CultureInfo.InvariantCulture, StyleConflictUnreadableFormat, error );

    public string SettingsSaveFailed( string name, string error ) =>
        string.Format( CultureInfo.InvariantCulture, SettingsSaveFailedFormat, name, error );

    public string SessionSavedAs( string? name ) =>
        string.Format( CultureInfo.InvariantCulture, SessionSavedAsFormat, name );

    public string SessionRenamed( string? name ) =>
        string.Format( CultureInfo.InvariantCulture, SessionRenamedFormat, name );

    public string SanitizedCopySaved( string? file, string? visualWarning ) =>
        string.Format( CultureInfo.InvariantCulture, SanitizedCopySavedFormat, file, visualWarning );

    public string SessionFailed( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, SessionFailedFormat, reason );

    public string SessionNotOpened( string error ) =>
        string.Format( CultureInfo.InvariantCulture, SessionNotOpenedFormat, error );

    public string NoticeAndWarning( string notice, string warning ) =>
        string.Format( CultureInfo.InvariantCulture, NoticeAndWarningFormat, notice, warning );

    public string ImportImageFailed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, ImportImageFailedFormat, error );

    public string OpenSessionFailed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, OpenSessionFailedFormat, error );

    public string AnnotatedCaptureUnavailable( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, AnnotatedCaptureUnavailableFormat, reason );

    public string RestoredAnnotations( int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? RestoredAnnotationsOneFormat : RestoredAnnotationsManyFormat, count );

    public string PreferredOutputMissing( string name ) =>
        string.Format( CultureInfo.InvariantCulture, PreferredOutputMissingFormat, name );

    public string RecentSessionMissing( string name ) =>
        string.Format( CultureInfo.InvariantCulture, RecentSessionMissingFormat, name );

    public string SessionConflictCopy( string notice, string copy ) =>
        string.Format( CultureInfo.InvariantCulture, SessionConflictCopyFormat, notice, copy );

    public string SessionDeferredCleanup( string notice ) =>
        string.Format( CultureInfo.InvariantCulture, SessionDeferredCleanupFormat, notice );

    public string SessionConflictDeferredCleanup( string notice, string copy ) =>
        string.Format( CultureInfo.InvariantCulture, SessionConflictDeferredCleanupFormat, notice, copy );

    public string VisualOnlyWarning( string modes ) =>
        string.Format( CultureInfo.InvariantCulture, VisualOnlyWarningFormat, modes );
}
