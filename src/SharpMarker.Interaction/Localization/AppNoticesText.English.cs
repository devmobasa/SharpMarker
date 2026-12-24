namespace SharpMarker.Interaction.Localization;

public sealed partial class AppNoticesText
{
    public static AppNoticesText English { get; } = new( )
    {
        DebugInfoCollecting = "Collecting debug info…",
        DebugInfoAlreadyCollecting = "Already collecting debug info",
        DebugInfoCopied = "Debug info copied · paste it into a bug report",
        DebugInfoNotCopied = "Debug info could not be copied to the clipboard",
        RecentSessionMissingFormat = "{0} · missing",
        SessionConflictCopyFormat = "{0} · original preserved; changes saved as {1}",
        SessionDeferredCleanupFormat = "{0} · cleanup or recent-list update deferred",
        SessionConflictDeferredCleanupFormat = "{0} · original preserved; changes saved as {1} · cleanup or recent-list update deferred",
        VisualOnlyWarningFormat = " · visual only: {0}",
        TrayBusy = "Finish the current interaction before using the tray",
        OperationBusy = "Finish the current operation first",
        OperationBlockedFormat = "Finish the current operation first: {0}",
        UpdateSettingsInvalid = "Update check skipped: fix the update settings first",
        UpdateAlreadyChecking = "Already checking for updates",
        UpdateChecking = "Checking for updates…",
        UpdateTitle = "Wayscriber updates",
        ConfigurationSessionUnreadable = "Configuration not applied: session settings could not be read · keeping previous settings",
        ConfigurationInvalidValues = "Configuration has invalid values; valid settings were applied.",
        StyleSaved = "Style library saved",
        StyleConflict = "Presets were changed in Settings; your last preset change was not saved.",
        MissingImageObject = "An image object is missing. Restore its asset file, then choose Retry image.",
        MissingPageImage = "A page image is missing. Restore its asset file, then choose Retry page image.",
        SessionCreated = "Session created",
        SessionOpened = "Session opened",
        RecentSessionRemoved = "Recent session removed",
        ConfigurationNotAppliedFormat = "Configuration not applied: {0} · keeping previous settings",
        ConfigurationNotReadFormat = "Configuration not read: {0}",
        UpdateDisabledFormat = "Update check is off for this run ({0}=1)",
        InstalledReleaseFormat = "Updated to {0}",
        StyleRestoreFailedFormat = "Style library could not be restored: {0}",
        StyleReloadFailedFormat = "Style library not applied: {0} · keeping the current presets",
        StyleConflictUnreadableFormat = "Presets were changed in Settings; your last preset change was not saved. " +
            "The file cannot be read: {0} · keeping the current presets",
        SettingsSaveFailedFormat = "{0} could not be saved: {1}",
        SessionSavedAsFormat = "Session saved as {0}",
        SessionRenamedFormat = "Session renamed to {0}",
        SanitizedCopySavedFormat = "Sanitized copy saved: {0}{1} · original still holds unredacted pixels",
        SessionFailedFormat = "Session operation failed: {0}",
        SessionNotOpenedFormat = "Session was not opened: {0}",
        NoticeAndWarningFormat = "{0} · {1}",
        ImportImageFailedFormat = "Import image: {0}",
        OpenSessionFailedFormat = "Open session: {0}",
        AnnotatedCaptureUnavailableFormat = "Annotated capture is unavailable: {0}",
        RestoredAnnotationsOneFormat = "Restored {0} annotation from last session",
        RestoredAnnotationsManyFormat = "Restored {0} annotations from last session",
        PreferredOutputMissingFormat = "Preferred monitor {0} is not connected · opened on another monitor"
    };
}
