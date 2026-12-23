using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class InteractionController
{
    /// <summary>
    /// The saved tour and tip state, read off the owner thread; until it arrives neither shows. What a tour replayed meanwhile did comes back
    /// to be saved.
    /// </summary>
    public Outcome ConfigureOnboarding( OnboardingDocument document, bool offerBackground = false, bool showing = true, Func<string?>? showHideKey = null,
        string? releaseNotice = null )
    {
        if ( showHideKey is not null )
        {
            _runtime.Onboarding.ConfigureDesktop( showHideKey, 0 );
        }

        _runtime.Onboarding.Configure( document, offerBackground, showing, releaseNotice );

        return _runtime.SettleAfterChange( Outcome.Ignored );
    }

    [SettlesNothing( "The tour card reads what can be imported as each frame is built." )]
    public void ConfigureTourImport( TourImportPreview preview ) => _runtime.Onboarding.ConfigureImport( preview );

    /// <summary>Show an explicitly chosen startup board before offering the automatic tour on the next showing.</summary>
    [SettlesNothing( "It holds the automatic tour back until the showing ends; the opening that follows settles before its first frame." )]
    public void DeferAutomaticTour( ) => _runtime.Onboarding.SetAutomaticTourDeferred( true );

    [SettlesNothing( "The tour card reads the action as each frame is built; without one, a waiting Space tap is canceled too, which no frame shows." )]
    public void ConfigureTourPermission( Action? open ) => _runtime.Onboarding.ConfigurePermission( open );

    [SettlesNothing( "The tour card reads the key and the parts as each frame is built." )]
    public void ConfigureTourDesktop( Func<string?> showHideKey, int integrationParts = 0 ) =>
        _runtime.Onboarding.ConfigureDesktop( showHideKey, integrationParts );

    public OnboardingDocument? OnboardingProgress => _runtime.Onboarding.Progress;

    public Outcome BeginOnboardingShowing( )
    {
        _runtime.Decisions.Opening( );
        _runtime.Onboarding.BeginShowing( );

        return _runtime.SettleAfterChange( Outcome.Ignored );
    }

    /// <summary>Updates the candidate for the quiet-overlay notice. A null result withdraws a pending candidate.</summary>
    public Outcome OfferInstalledRelease( string? version )
    {
        _runtime.Onboarding.SetReleaseNotice( version );
        _runtime.Onboarding.BeginShowing( );

        return _runtime.SettleAfterChange( Outcome.Ignored );
    }

    public Outcome BackgroundModeFinished( string? path, string? failure, ConfiguratorFieldTarget? field = null ) =>
        _runtime.SettleAfterChange( _runtime.Onboarding.BackgroundFinished( path, failure, field ) );
}
