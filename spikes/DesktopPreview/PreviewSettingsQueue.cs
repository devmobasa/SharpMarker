namespace SharpMarker.DesktopPreview;

/// <summary>Runs prepared writes in order without owner-thread continuations, so system shutdown can drain them before dispatcher exit.</summary>
internal sealed class PreviewSettingsQueue( Action<PreviewNotice, Exception?> report, PreviewFailures? failures = null )
{
    private bool _keepPaletteRecents;

    internal Task Saved { get; private set; } = Task.CompletedTask;

    internal void Save( HostSetting setting, Action write ) => Saved = SaveAfterAsync( Saved, setting, write );

    internal void Save( PreviewProfile profile, PreviewSettingsChange change )
    {
        switch ( change )
        {
            case PreviewToolbarChange toolbar:
                Save( HostSetting.Toolbar, profile.PrepareToolbar( toolbar.Toolbar ) );

                break;
            case PreviewOverlayChange overlay:
                Save( HostSetting.Overlay, profile.PrepareOverlay( overlay.Overlay ) );

                break;
            case PreviewPaletteRecentsChange palette:
                var writeRecents = profile.PreparePaletteRecents( palette.Recents );
                Save( HostSetting.PaletteRecents, ( ) =>
                {
                    if ( !_keepPaletteRecents )
                    {
                        writeRecents( );
                    }
                } );

                break;
            case PreviewConfigChange config:
                Save( HostSetting.Configuration, profile.PrepareConfig( config.Authored ) );

                break;
            case PreviewStylesChange styles:
                Save( HostSetting.Styles, profile.PrepareStyles( styles.Styles ) );

                break;
            case PreviewOnboardingChange onboarding:
                Save( HostSetting.TourProgress, profile.PrepareOnboarding( onboarding.Document ) );

                break;
        }
    }

    internal (PreviewProfile Profile, PreviewPreferences Preferences) LoadProfile( string root )
    {
        var profile = new PreviewProfile( root, _keepPaletteRecents, failures );
        var preferences = profile.Load( );
        if ( !_keepPaletteRecents && profile.KeepsPaletteRecents )
        {
            _keepPaletteRecents = true;

            // The read can block queued writes even if the owner discards its preferences as stale.
            foreach ( var problem in preferences.Problems )
            {
                report( problem, null );
            }

            preferences = preferences with { Problems = [] };
        }

        return (profile, preferences);
    }

    internal Task<T> Read<T>( Func<T> read )
    {
        var next = ReadAfterAsync( Saved, read );
        Saved = ReportReadFailureAsync( next );

        return next;
    }

    private async Task ReportReadFailureAsync( Task read )
    {
        try
        {
            await read.ConfigureAwait( false );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            report( text => PreviewFileIO.Describe( error, text ), error );
        }
    }

    private static async Task<T> ReadAfterAsync<T>( Task previous, Func<T> read )
    {
        await previous.ConfigureAwait( false );

        return await Task
            .Run( read )
            .ConfigureAwait( false );
    }

    internal bool DrainForShutdown( TimeSpan timeout ) => Saved.Wait( timeout );

    private async Task SaveAfterAsync( Task previous, HostSetting setting, Action write )
    {
        try
        {
            await previous
                .ConfigureAwait( false );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            report( text => PreviewFileIO.Describe( error, text ), error );
        }

        try
        {
            await Task
                .Run( write )
                .ConfigureAwait( false );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            report( text => text.HostProfile.NotSaved( text.HostProfile.Settings[setting], PreviewFileIO.Describe( error, text ) ), error );
        }
    }
}
