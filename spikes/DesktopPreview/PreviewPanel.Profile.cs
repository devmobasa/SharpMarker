using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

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

            if ( _quitting )
            {
                return;
            }

            _profile = loaded.Profile;
            ApplyProfilePreferences( loaded.Preferences );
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
            ReportSettingsError( $"Could not load the settings. {error.Message}" );
            if ( !OperatingSystem.IsWindows( ) )
            {
                _profile = new( root );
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
                return await Task.Run( ( ) => LoadProfile( root ) );
            }
            catch ( WindowsProfileBusyException ) when ( attempt < ProfileReloadTiming.WindowsAttempts && !_quitting )
            {
                await Task.Delay( ProfileReloadTiming.DebounceMilliseconds * attempt );
            }
        }
    }

    private void ApplyProfilePreferences( PreviewPreferences preferences )
    {
        _session.ApplyPreferences( preferences );
        _autosave.Observe( );
        RefreshLocalShortcut( );
        if ( _displaySelection.Prefer( preferences.Authored.Overlay.PreferredOutput ) )
        {
            RefreshDisplays( resetSelection: true );
        }
    }

    private static (PreviewProfile Profile, PreviewPreferences Preferences) LoadProfile( string root )
    {
        var profile = new PreviewProfile( root );

        return (profile, profile.Load( ));
    }

    private void SaveSettings( PreviewSettingsChange change )
    {
        if ( _quitting )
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
            QueueSettings( profile, change );
        }
        catch ( InvalidDataException error )
        {
            ReportSettingsError( error.Message );
        }
    }

    private void QueueSettings( PreviewProfile profile, PreviewSettingsChange change )
    {
        switch ( change )
        {
            case PreviewToolbarChange toolbar:
                _settingsSaves.Save( "toolbar", profile.PrepareToolbar( toolbar.Toolbar ) );

                break;
            case PreviewOverlayChange overlay:
                _settingsSaves.Save( "overlay choices", profile.PrepareOverlay( overlay.Overlay ) );

                break;
            case PreviewConfigChange config:
                _settingsSaves.Save( "settings", profile.PrepareConfig( config.Authored ) );

                break;
            case PreviewStylesChange styles:
                _settingsSaves.Save( "styles", profile.PrepareStyles( styles.Styles ) );

                break;
            case PreviewOnboardingChange onboarding:
                _settingsSaves.Save( "tour progress", profile.PrepareOnboarding( onboarding.Document ) );

                break;
        }
    }

    private void ReportSettingsError( string message )
    {
        Console.Error.WriteLine( message );
        Dispatcher.UIThread.Post( ( ) =>
        {
            if ( !_quitting )
            {
                _status.Text = message;
            }
        } );
    }
}
