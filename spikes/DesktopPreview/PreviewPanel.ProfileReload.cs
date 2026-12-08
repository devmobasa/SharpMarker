using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewPanel
{
    private PreviewProfileMonitor? _profileMonitor;

    private IDisposable? _profileReloadTimer;

    private long _profileRevision;

    private long _profileReloadRequest;

    /// <summary>Raised on the owner thread with the preferences a reload read and then put off, because a stroke was held.</summary>
    internal event Action<PreviewPreferences>? ProfileReloadDeferred;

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
            if ( _profile is not null )
            {
                preferences = preferences with { PaletteRecents = _session.Preferences.PaletteRecents };
            }

            var changed = _profile is null || !PreviewPreferenceComparison.AreSame( preferences, _session.Preferences );
            if ( changed && _recovery.Start == RecoveryStart.AwaitingProfile && _session.Controller.HasGesture )
            {
                RequestProfileReload( );
                ProfileReloadDeferred?.Invoke( preferences );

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
                return await _settingsSaves.Read( ( ) => _settingsSaves.LoadProfile( root ) );
            }
            catch ( WindowsProfileBusyException ) when ( attempt < ProfileReloadTiming.WindowsAttempts &&
                                          !_quitting && request == _profileReloadRequest )
            {
                await Task.Delay( ProfileReloadTiming.DebounceMilliseconds * attempt );
            }
        }
    }
}

internal static class ProfileReloadTiming
{
    internal const int DebounceMilliseconds = 150;

    internal const int WindowsAttempts = 4;

    internal const int WindowsRetrySeconds = 2;
}
