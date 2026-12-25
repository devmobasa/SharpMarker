using Avalonia.Threading;
using SharpMarker.Config;

namespace SharpMarker.Desktop;

/// <summary>
/// The toolbar, overlay, settings and style choices live in the preview's own profile beside the shortcut, apart from the drawing and its
/// recovery copies. The engine asks for each write; the profile prepares it on the owner thread and the queue runs it on a worker.
/// </summary>
internal sealed class PanelProfile
{
    private readonly PreviewSession _session;

    private readonly PreviewCanvas _canvas;

    private readonly PanelGate _gate;

    private readonly PanelStatus _status;

    private readonly string _stateDirectory;

    private readonly Func<RecoveryStart> _recoveryStart;

    private readonly Func<Task> _startRecovery;

    private readonly PreviewSettingsQueue _settingsSaves;

    private PreviewProfile? _profile;

    private Task? _windowsProfileStartup;

    private long _windowsProfileChanges;

    private PreviewProfileMonitor? _profileMonitor;

    private IDisposable? _profileReloadTimer;

    private long _profileRevision;

    private long _profileReloadRequest;

    internal PanelProfile( PreviewSession session, PreviewCanvas canvas, PanelGate gate, PanelStatus status, string stateDirectory,
        Func<RecoveryStart> recoveryStart, Func<Task> startRecovery )
    {
        ArgumentNullException.ThrowIfNull( session );
        ArgumentNullException.ThrowIfNull( canvas );
        ArgumentNullException.ThrowIfNull( gate );
        ArgumentNullException.ThrowIfNull( status );
        ArgumentNullException.ThrowIfNull( stateDirectory );
        ArgumentNullException.ThrowIfNull( recoveryStart );
        ArgumentNullException.ThrowIfNull( startRecovery );

        _session = session;
        _canvas = canvas;
        _gate = gate;
        _status = status;
        _stateDirectory = stateDirectory;
        _recoveryStart = recoveryStart;
        _startRecovery = startRecovery;
        _settingsSaves = new( ReportSettingsError, _session.Links.Failures );
    }

    internal event Action<PreviewPreferences>? Applied;

    internal event Action? ConfigChanged;

    /// <summary>Raised on the owner thread with the preferences a reload read and then put off, because a stroke was held.</summary>
    internal event Action<PreviewPreferences>? ReloadDeferred;

    internal string StateDirectory => _stateDirectory;

    internal PreviewSettingsQueue SettingsSaves => _settingsSaves;

    /// <summary>Completes after all queued writes have succeeded or reported their failure.</summary>
    internal Task SettingsSaved => _settingsSaves.Saved;

    internal bool HasProfile => _profile is not null;

    internal Task WindowsStartup => _windowsProfileStartup ?? Task.CompletedTask;

    internal Task InitializeWindowsAsync( ) => _windowsProfileStartup ??= RestoreAsync( );

    internal async Task RestoreAsync( )
    {
        var root = _stateDirectory;
        try
        {
            if ( OperatingSystem.IsWindows( ) )
            {
                _profileMonitor = new( root, ProfileChanged );
            }

            var observed = Interlocked.Read( ref _windowsProfileChanges );
            var loaded = await ReadStartupProfileAsync( root );

            if ( _gate.Quitting )
            {
                return;
            }

            _profile = loaded.Profile;
            ApplyProfilePreferences( loaded.Profile, loaded.Preferences );
            foreach ( var problem in loaded.Preferences.Problems )
            {
                ReportSettingsError( problem );
            }

            _profileMonitor ??= new( root, RequestReload );
            if ( observed != Interlocked.Read( ref _windowsProfileChanges ) )
            {
                RequestReload( );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            ReportSettingsError( text => text.HostProfile.NotLoaded( PreviewFileIO.Describe( error, text ) ), error );
            if ( !OperatingSystem.IsWindows( ) )
            {
                _profile = new( root, failures: _session.Links.Failures );
            }
            else if ( error is IOException && _profileMonitor is not null )
            {
                RequestReload( TimeSpan.FromSeconds( ProfileReloadTiming.WindowsRetrySeconds ) );
            }
        }
    }

    internal void RequestReload( TimeSpan delay ) => Dispatcher.UIThread.Post( ( ) =>
    {
        if ( _gate.Quitting )
        {
            return;
        }

        _profileReloadTimer?.Dispose( );
        _profileReloadTimer = DispatcherTimer.RunOnce( ( ) => _ = ReloadAsync( ), delay );
    } );

    internal async Task ReloadAsync( )
    {
        if ( _gate.Quitting || _profile is null &&
             (!OperatingSystem.IsWindows( ) || _profileMonitor is null || _windowsProfileStartup is not { IsCompleted: true }) )
        {
            return;
        }

        var revision = _profileRevision;
        var request = ++_profileReloadRequest;
        var root = _stateDirectory;
        try
        {
            var (profile, preferences) = await ReadReloadProfileAsync( root, request );
            if ( _gate.Quitting || request != _profileReloadRequest )
            {
                return;
            }

            if ( revision != _profileRevision )
            {
                RequestReload( );

                return;
            }

            preferences = _profile is null ? preferences : preferences with { PaletteRecents = _session.Preferences.PaletteRecents };
            var changed = PreviewPreferenceComparison.IsChange( preferences, _session.Preferences, firstProfile: _profile is null );
            if ( changed && _recoveryStart( ) == RecoveryStart.AwaitingProfile && _session.Controller.HasGesture )
            {
                RequestReload( );
                ReloadDeferred?.Invoke( preferences );

                return;
            }

            // A reload has its own stores. It cannot refresh the baseline of writes prepared while it was reading.
            _profile = profile;
            if ( changed )
            {
                ApplyProfilePreferences( profile, preferences );
                _canvas.RequestFrame( );
            }

            foreach ( var problem in preferences.Problems )
            {
                ReportSettingsError( problem );
            }

            if ( _recoveryStart( ) == RecoveryStart.AwaitingProfile )
            {
                await _startRecovery( );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            ReportSettingsError( text => text.HostProfile.NotReloaded( PreviewFileIO.Describe( error, text ) ), error );
            if ( OperatingSystem.IsWindows( ) && error is IOException && request == _profileReloadRequest &&
                 (_recoveryStart( ) == RecoveryStart.AwaitingProfile || error is WindowsProfileBusyException) )
            {
                RequestReload( TimeSpan.FromSeconds( ProfileReloadTiming.WindowsRetrySeconds ) );
            }
        }
    }

    internal void SaveSettings( PreviewSettingsChange change )
    {
        if ( _gate.Quitting )
        {
            return;
        }

        _profileRevision++;
        if ( change is PreviewConfigChange )
        {
            ConfigChanged?.Invoke( );
        }

        if ( _profile is not { } profile )
        {
            return;
        }

        try
        {
            _settingsSaves.Save( profile, change );
        }
        catch ( PreviewNoticeException error )
        {
            ReportSettingsError( error.Notice, error );
        }
    }

    internal void StopWatching( )
    {
        _profileMonitor?.Dispose( );
        _profileReloadTimer?.Dispose( );
    }

    internal void DrainForShutdown( )
    {
        if ( !_settingsSaves.DrainForShutdown( TimeSpan.FromSeconds( SettingsShutdownTimeoutSeconds ) ) )
        {
            _session.Links.Failures.Report( PreviewFailureNames.SettingsShutdown );
        }
    }

    private void ProfileChanged( )
    {
        Interlocked.Increment( ref _windowsProfileChanges );
        RequestReload( );
    }

    private void RequestReload( ) => RequestReload( TimeSpan.FromMilliseconds( ProfileReloadTiming.DebounceMilliseconds ) );

    private async Task<(PreviewProfile Profile, PreviewPreferences Preferences)> ReadStartupProfileAsync( string root )
    {
        for ( var attempt = 1; ; attempt++ )
        {
            try
            {
                return await Task.Run( ( ) => _settingsSaves.LoadProfile( root ) );
            }
            catch ( WindowsProfileBusyException ) when ( attempt < ProfileReloadTiming.WindowsAttempts && !_gate.Quitting )
            {
                await Task.Delay( ProfileReloadTiming.DebounceMilliseconds * attempt );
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
                                          !_gate.Quitting && request == _profileReloadRequest )
            {
                await Task.Delay( ProfileReloadTiming.DebounceMilliseconds * attempt );
            }
        }
    }

    private void ApplyProfilePreferences( PreviewProfile profile, PreviewPreferences preferences )
    {
        _session.ApplyPreferences( preferences );
        Applied?.Invoke( preferences );
        _settingsSaves.Save( HostSetting.ReleaseNotice, profile.SeedReleaseMarker );
    }

    private void ReportSettingsError( PreviewNotice notice, Exception? error = null )
    {
        _session.Links.Failures.Report( PreviewFailureNames.Settings, error );
        Dispatcher.UIThread.Post( ( ) =>
        {
            if ( !_gate.Quitting )
            {
                _status.Set( notice( _session.Controller.UiText ) );
            }
        } );
    }

    private const int SettingsShutdownTimeoutSeconds = 2;
}

internal static class ProfileReloadTiming
{
    internal const int DebounceMilliseconds = 150;

    internal const int WindowsAttempts = 4;

    internal const int WindowsRetrySeconds = 2;
}
