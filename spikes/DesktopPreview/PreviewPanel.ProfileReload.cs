using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Services.Styles;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewPanel
{
    private PreviewProfileMonitor? _profileMonitor;

    private IDisposable? _profileReloadTimer;

    private long _profileRevision;

    private long _profileReloadRequest;

    private void RequestProfileReload( ) => RequestProfileReload( TimeSpan.FromMilliseconds( ProfileReloadTiming.DebounceMilliseconds ) );

    private void RequestProfileReload( TimeSpan delay ) => Dispatcher.UIThread.Post( ( ) =>
    {
        if ( _quitting )
        {
            return;
        }

        _profileReloadTimer?.Dispose( );
        _profileReloadTimer = DispatcherTimer.RunOnce( ( ) => _ = ReloadProfileAsync( ), delay );
    } );

    internal async Task ReloadProfileAsync( )
    {
        if ( _quitting || _profile is null &&
             (!OperatingSystem.IsWindows( ) || _profileMonitor is null || _windowsProfileStartup is not { IsCompleted: true }) )
        {
            return;
        }

        var revision = _profileRevision;
        var request = ++_profileReloadRequest;
        var root = StateDirectory;
        try
        {
            var loaded = await ReadReloadProfileAsync( root, request );
            if ( _quitting || request != _profileReloadRequest )
            {
                return;
            }

            if ( revision != _profileRevision )
            {
                RequestProfileReload( );

                return;
            }

            var preferences = loaded.Preferences;
            var changed = !SamePreferences( preferences, _session.Preferences );
            if ( changed && _recovery.Start == RecoveryStart.AwaitingProfile && _session.Controller.HasGesture )
            {
                RequestProfileReload( );

                return;
            }

            // A reload has its own stores. It cannot refresh the baseline of writes prepared while it was reading.
            _profile = loaded.Profile;
            if ( changed )
            {
                ApplyProfilePreferences( preferences );
                _canvas.RequestFrame( );
            }

            foreach ( var problem in preferences.Problems )
            {
                ReportSettingsError( problem );
            }

            if ( _recovery.Start == RecoveryStart.AwaitingProfile )
            {
                await InitializeRecoveryAsync( );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            ReportSettingsError( $"Could not reload the settings. {error.Message}" );
            if ( OperatingSystem.IsWindows( ) && error is IOException && request == _profileReloadRequest &&
                 (_recovery.Start == RecoveryStart.AwaitingProfile || error is WindowsProfileBusyException) )
            {
                RequestProfileReload( TimeSpan.FromSeconds( ProfileReloadTiming.WindowsRetrySeconds ) );
            }
        }
    }

    private async Task<(PreviewProfile Profile, PreviewPreferences Preferences)> ReadReloadProfileAsync( string root, long request )
    {
        for ( var attempt = 1; ; attempt++ )
        {
            try
            {
                return await _settingsSaves.Read( ( ) => LoadProfile( root ) );
            }
            catch ( WindowsProfileBusyException ) when ( attempt < ProfileReloadTiming.WindowsAttempts &&
                                          !_quitting && request == _profileReloadRequest )
            {
                await Task.Delay( ProfileReloadTiming.DebounceMilliseconds * attempt );
            }
        }
    }

    private static bool SamePreferences( PreviewPreferences left, PreviewPreferences right ) =>
        left.DefaultSessionConfigReadable == right.DefaultSessionConfigReadable &&
        ConfigurationStore.Format( left.Authored ) == ConfigurationStore.Format( right.Authored ) &&
        SameValue( left.Toolbar, right.Toolbar, ConfigJson.Default.ToolbarConfig ) &&
        SameValue( left.Overlay, right.Overlay, ConfigJson.Default.OverlayPreferences ) &&
        SameValue( left.Onboarding, right.Onboarding, OnboardingJson.Default.OnboardingDocument ) &&
        SameValue( left.Styles, right.Styles, StyleLibraryJson.Default.StyleLibrary );

    private static bool SameValue<T>( T left, T right, JsonTypeInfo<T> type ) =>
        JsonSerializer.Serialize( left, type ) == JsonSerializer.Serialize( right, type );
}

internal static class ProfileReloadTiming
{
    internal const int DebounceMilliseconds = 150;

    internal const int WindowsAttempts = 4;

    internal const int WindowsRetrySeconds = 2;
}
