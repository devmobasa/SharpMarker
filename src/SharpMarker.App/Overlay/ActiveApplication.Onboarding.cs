using SharpMarker.Config;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

internal sealed partial class ActiveApplication
{
    private OnboardingStore? _onboarding;

    private Task _onboardingWork = Task.CompletedTask;

    private long _releaseNoticeRevision;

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
        _onboardingWork = Task.Run( ( ) =>
        {
            var document = store.Load( existing );
            _completions.Post( new OnboardingFound( document, File.Exists( _paths.ServiceUnit ) ) );

            WhatsNewStore.Seed( _paths, AppBuild.InformationalVersion );
        } );
    }

    /// <summary>The saved state arrives; a save of what a tour replayed meanwhile did goes out with it.</summary>
    private void ConfigureOnboarding( OnboardingFound found )
    {
        var offer = !_daemonMode && !found.BackgroundInstalled;
        Run( _controller.ConfigureOnboarding( found.Document, offer, _failures.OpeningFinished ) );

        ReadReleaseNotice( );
    }

    /// <summary>Read the marker for this showing at opening and again when Settings gives the overlay back.</summary>
    private void ReadReleaseNotice( bool afterSettings = false )
    {
        if ( !_failures.OpeningFinished || Overlay is not { } overlay || _controller.OnboardingProgress is not { } progress )
        {
            return;
        }

        if ( afterSettings )
        {
            // The old candidate can become eligible as soon as the overlay returns.
            _releaseNoticeRevision++;
            Run( _controller.OfferInstalledRelease( null ) );
        }

        var revision = _releaseNoticeRevision;
        _ = Task.Run( ( ) =>
        {
            var release = WhatsNewStore.PendingNotice( _paths, AppBuild.InformationalVersion, progress.LastNotifiedRelease );
            _completions.Post( new InstalledReleaseFound( overlay, release, revision ) );
        } );
    }

    private void OfferReleaseNotice( InstalledReleaseFound found )
    {
        if ( !ReferenceEquals( found.Overlay, Overlay ) || found.Revision != _releaseNoticeRevision )
        {
            return;
        }

        Run( _controller.OfferInstalledRelease( found.Release ) );
    }

    private void SaveOnboarding( OnboardingDocument document )
    {
        if ( _onboarding is { } store )
        {
            Settings.WriteSettings( SettingsWriteKind.TourProgress, ( ) => store.Save( document ) );
        }
    }
}
