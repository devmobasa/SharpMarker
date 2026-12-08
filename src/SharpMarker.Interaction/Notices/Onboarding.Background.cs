using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Notices;

internal sealed partial class Onboarding
{
    private const string BackgroundToast = "background-mode-toast";

    private const string DismissBackground = "dismiss-background-mode";

    private bool _backgroundAvailable;

    private TourText? _stepsText;

    private bool _stepsBackground;

    private ImmutableArray<TourStep> _steps;

    internal bool BackgroundStep => Touring && CanOfferBackground && _saved.Step == UiText.Tour.Steps.Length;

    private bool CanOfferBackground => _backgroundAvailable && !_saved.BackgroundAnswered;

    internal ImmutableArray<TourStep> Steps
    {
        get
        {
            var text = UiText.Tour;
            var background = CanOfferBackground;
            if ( !ReferenceEquals( _stepsText, text ) || _stepsBackground != background )
            {
                _stepsText = text;
                _stepsBackground = background;
                _steps = background ? text.Steps.Add( text.BackgroundStep ) : text.Steps;
            }

            return _steps;
        }
    }

    internal bool CanNavigate( KeyEvent key ) => CardShown && Quiet && !owner.Router.IsForwardingKey && owner.TemporaryEraser.HeldMode is null &&
        key is { Pressed: true, Repeat: false, Mods: Modifiers.None };

    internal bool CanAnswerBackground( KeyEvent key ) => BackgroundStep && CanNavigate( key ) && key.Key is KeyCode.Y or KeyCode.N;

    internal Outcome AnswerBackground( bool enable )
    {
        if ( !BackgroundStep )
        {
            return Outcome.Consumed;
        }

        _saved = _saved with { BackgroundAnswered = true, BackgroundEnabled = false };
        _dirty = true;
        Finish( TourProgress.Completed );
        if ( enable )
        {
            return Outcome.With( new SetupBackgroundMode( ) );
        }

        TellBackground( UiText.Tour.BackgroundLater, settings: true );

        return Outcome.Consumed;
    }

    internal Outcome BackgroundFinished( string? path, string? failure, ConfiguratorFieldTarget? field = null )
    {
        _saved = _saved with { BackgroundEnabled = failure is null };
        _dirty = true;
        if ( failure is null )
        {
            TellBackground( UiText.Tour.BackgroundSucceeded( path ?? "" ) );
        }
        else if ( field is not null )
        {
            owner.Results.Settings( UiText.Tour.BackgroundFailed( failure ), field );
        }
        else
        {
            TellBackground( UiText.Tour.BackgroundFailed( failure ), settings: true );
        }

        return Settle( );
    }

    private void TellBackground( string message, bool settings = false )
    {
        if ( settings )
        {
            owner.Offer( BackgroundToast, message,
                new( ConfiguratorSections.Background, UiText.Feedback.Settings, ( ) => owner.Chrome.OpenConfigurator( ConfiguratorSections.Background ) ) );

            return;
        }

        owner.Offer( BackgroundToast, message, new( DismissBackground, UiText.Tour.GotIt, ( ) =>
        {
            owner.CloseToast( );

            return Outcome.Consumed;
        } ) );
    }
}
