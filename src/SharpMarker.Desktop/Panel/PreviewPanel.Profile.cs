using Avalonia.Threading;
using SharpMarker.Config;

namespace SharpMarker.Desktop;

/// <summary>
/// The toolbar, overlay, settings and style choices live in the preview's own profile beside the shortcut, apart from the drawing and its
/// recovery copies. The engine asks for each write; the profile prepares it on the owner thread and the queue runs it on a worker.
/// </summary>
internal sealed partial class PreviewPanel
{
    private PreviewProfile? _profile;

    private Task? _windowsProfileStartup;

    private long _windowsProfileChanges;

    private readonly PreviewSettingsQueue _settingsSaves;

    /// <summary>Completes after all queued writes have succeeded or reported their failure.</summary>
    internal Task SettingsSaved => _settingsSaves.Saved;

    internal Task InitializeWindowsProfileAsync( ) => _windowsProfileStartup ??= RestoreProfileAsync( );

    private void ProfileChanged( )
    {
        Interlocked.Increment( ref _windowsProfileChanges );
        RequestProfileReload( );
    }

    private async Task RestoreProfileAsync( )
    {
        var root = StateDirectory;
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

            _profileMonitor ??= new( root, RequestProfileReload );
            if ( observed != Interlocked.Read( ref _windowsProfileChanges ) )
            {
                RequestProfileReload( );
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
                RequestProfileReload( TimeSpan.FromSeconds( ProfileReloadTiming.WindowsRetrySeconds ) );
            }
        }
    }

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

    private void ApplyProfilePreferences( PreviewProfile profile, PreviewPreferences preferences )
    {
        _session.ApplyPreferences( preferences );
        _autosave.Observe( );
        RefreshLocalShortcut( );
        if ( _displaySelection.Prefer( preferences.Authored.Overlay.PreferredOutput ) )
        {
            RefreshDisplays( resetSelection: true );
        }

        _settingsSaves.Save( HostSetting.ReleaseNotice, profile.SeedReleaseMarker );
    }

    private void SaveSettings( PreviewSettingsChange change )
    {
        if ( _gate.Quitting )
        {
            return;
        }

        _profileRevision++;
        if ( change is PreviewConfigChange )
        {
            RefreshLocalShortcut( );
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
}
