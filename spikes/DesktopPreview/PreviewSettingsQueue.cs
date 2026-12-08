namespace SharpMarker.DesktopPreview;

/// <summary>Runs prepared writes in order without owner-thread continuations, so system shutdown can drain them before dispatcher exit.</summary>
internal sealed class PreviewSettingsQueue( Action<string> report )
{
    private bool _keepPaletteRecents;

    internal Task Saved { get; private set; } = Task.CompletedTask;

    internal void Save( string name, Action write ) => Saved = SaveAfterAsync( Saved, name, write );

    internal void Save( PreviewProfile profile, PreviewSettingsChange change )
    {
        switch ( change )
        {
            case PreviewToolbarChange toolbar:
                Save( "toolbar", profile.PrepareToolbar( toolbar.Toolbar ) );

                break;
            case PreviewOverlayChange overlay:
                Save( "overlay choices", profile.PrepareOverlay( overlay.Overlay ) );

                break;
            case PreviewPaletteRecentsChange palette:
                var writeRecents = profile.PreparePaletteRecents( palette.Recents );
                Save( "palette recents", ( ) =>
                {
                    if ( !_keepPaletteRecents )
                    {
                        writeRecents( );
                    }
                } );

                break;
            case PreviewConfigChange config:
                Save( "settings", profile.PrepareConfig( config.Authored ) );

                break;
            case PreviewStylesChange styles:
                Save( "styles", profile.PrepareStyles( styles.Styles ) );

                break;
            case PreviewOnboardingChange onboarding:
                Save( "tour progress", profile.PrepareOnboarding( onboarding.Document ) );

                break;
        }
    }

    internal (PreviewProfile Profile, PreviewPreferences Preferences) LoadProfile( string root )
    {
        var profile = new PreviewProfile( root, _keepPaletteRecents );
        var preferences = profile.Load( );
        if ( !_keepPaletteRecents && profile.KeepsPaletteRecents )
        {
            _keepPaletteRecents = true;

            // The read can block queued writes even if the owner discards its preferences as stale.
            foreach ( var problem in preferences.Problems )
            {
                report( problem );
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
            report( error.Message );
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

    private async Task SaveAfterAsync( Task previous, string name, Action write )
    {
        try
        {
            await previous
                .ConfigureAwait( false );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            report( error.Message );
        }

        try
        {
            await Task
                .Run( write )
                .ConfigureAwait( false );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            report( $"Could not save the {name}. {error.Message}" );
        }
    }
}
