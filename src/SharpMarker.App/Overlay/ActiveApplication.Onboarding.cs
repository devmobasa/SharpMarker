using SharpMarker.Config;

namespace SharpMarker.App;

internal sealed partial class ActiveApplication
{
    private OnboardingStore? _onboarding;

    private Task _onboardingWork = Task.CompletedTask;

    /// <summary>
    /// Reads <c>onboarding.json</c> off the owner thread, so opening never waits for it; until it arrives neither the tour nor a tip shows.
    /// A profile used before the tour existed counts as toured: one with a session, toolbar state, a style library or a session list. They
    /// are looked for here, before this run writes any of them.
    /// </summary>
    private void LoadOnboarding( bool restoredSession )
    {
        var existing = restoredSession ||
                       File.Exists( _paths.DefaultSession ) ||
                       File.Exists( _paths.Ui ) ||
                       File.Exists( _paths.Styles ) ||
                       File.Exists( _paths.Catalogue );

        var store = new OnboardingStore( _paths.Onboarding );
        _onboarding = store;
        _onboardingWork = Task.Run( ( ) => _completions.Post( new OnboardingFound( store.Load( existing ), File.Exists( _paths.ServiceUnit ) ) ) );
    }

    /// <summary>The saved state arrives; a save of what a tour replayed meanwhile did goes out with it.</summary>
    private void ConfigureOnboarding( OnboardingFound found )
    {
        var offer = !_daemonMode && !found.BackgroundInstalled;
        foreach ( var effect in _controller.ConfigureOnboarding( found.Document, offer, _failures.OpeningFinished )
                     .Effects )
        {
            Effects( effect );
        }
    }

    private void SaveOnboarding( OnboardingDocument document )
    {
        if ( _onboarding is { } store )
        {
            Settings.WriteSettings( SettingsWriteKind.TourProgress, ( ) => store.Save( document ) );
        }
    }
}
