namespace SharpMarker.DesktopPreview;

/// <summary>Runs prepared writes in order without owner-thread continuations, so system shutdown can drain them before dispatcher exit.</summary>
internal sealed class PreviewSettingsQueue( Action<string> report )
{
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
                Save( "palette recents", profile.PreparePaletteRecents( palette.Recents ) );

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
