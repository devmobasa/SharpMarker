namespace SharpMarker.App;

internal static partial class OwnerMap
{
    internal static IReadOnlyDictionary<Type, EffectOwner> Results { get; } = new Dictionary<Type, EffectOwner>
    {
        [typeof( ShowRequested )] = EffectOwner.Showing,
        [typeof( ToggleRequested )] = EffectOwner.Showing,
        [typeof( PassthroughRequested )] = EffectOwner.Showing,
        [typeof( DrawRequested )] = EffectOwner.Showing,
        [typeof( CommandRequested )] = EffectOwner.Showing,
        [typeof( HoldDeadline )] = EffectOwner.Showing,
        [typeof( QuestionWake )] = EffectOwner.Showing,
        [typeof( StopRequested )] = EffectOwner.Showing,
        [typeof( FocusedOutputFound )] = EffectOwner.Showing,
        [typeof( ActivationRequested )] = EffectOwner.Desktop,
        [typeof( BackgroundSetupFinished )] = EffectOwner.Desktop,
        [typeof( CommandHistoryAsked )] = EffectOwner.Desktop,
        [typeof( DebugInfoCopied )] = EffectOwner.Desktop,
        [typeof( DesktopNotificationFinished )] = EffectOwner.Desktop,
        [typeof( SessionLocked )] = EffectOwner.Desktop,
        [typeof( ShortcutReceived )] = EffectOwner.Desktop,
        [typeof( ShortcutsLost )] = EffectOwner.Desktop,
        [typeof( TourDesktopFound )] = EffectOwner.Desktop,
        [typeof( TrayRequested )] = EffectOwner.Desktop,
        [typeof( RecentScreenshotsChanged )] = EffectOwner.Desktop,
        [typeof( RecentScreenshotChecked )] = EffectOwner.Desktop,
        [typeof( UpdateChecked )] = EffectOwner.Desktop,
        [typeof( PendingAssetsChecked )] = EffectOwner.Sessions,
        [typeof( RecentSessionsFound )] = EffectOwner.Sessions,
        [typeof( RecoveriesFound )] = EffectOwner.Sessions,
        [typeof( SaveCompleted )] = EffectOwner.Sessions,
        [typeof( AppearanceObserved )] = EffectOwner.Settings,
        [typeof( ConfigChanged )] = EffectOwner.Settings,
        [typeof( FontsFound )] = EffectOwner.Settings,
        [typeof( SettingWritten )] = EffectOwner.Settings,
        [typeof( StyleLibraryChanged )] = EffectOwner.Settings,
        [typeof( AcquisitionBoundary )] = EffectOwner.Capture,
        [typeof( DirectCaptureAbandoned )] = EffectOwner.Capture,
        [typeof( DirectCaptureRequest )] = EffectOwner.Capture,
        [typeof( RecordingAbandoned )] = EffectOwner.Capture,
        [typeof( RecordingDiscoveryRequested )] = EffectOwner.Capture,
        [typeof( RecordingFound )] = EffectOwner.Capture,
        [typeof( RecordingRefreshed )] = EffectOwner.Capture,
        [typeof( RecordingStopped )] = EffectOwner.Capture,
        [typeof( WindowsFound )] = EffectOwner.Capture,
#if WAYSCRIBER_DIAGNOSTICS
        [typeof( DiagnosticRequest )] = EffectOwner.Application,
#endif
        [typeof( OnboardingFound )] = EffectOwner.Application,
        [typeof( InstalledReleaseFound )] = EffectOwner.Application,
        [typeof( RemoteAsked )] = EffectOwner.Application,
        [typeof( PortalLayoutRequest )] = EffectOwner.Application,
        [typeof( ServiceCompleted )] = EffectOwner.Application,
        [typeof( ServiceProgress )] = EffectOwner.Application
    };
}
