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

    private Func<string?>? _showHideKey;

    private int _integrationParts;

    private TourImportPreview? _import;

    private bool _stepsImport;

    private bool _stepsPermission;

    private Action? _openPermission;

    private int PermissionIndex => UiText.Tour.Steps.Length + (CanOfferBackground ? 1 : 0);

    internal bool PermissionStep => Touring && _openPermission is not null && _saved.Step == PermissionIndex;

    internal Outcome OpenPermission( )
    {
        _openPermission?.Invoke( );

        return Outcome.Consumed;
    }

    private bool CanOfferImport => _import is not null && !_saved.ImportAnswered;

    internal bool ImportStep => Touring && CanOfferImport && _saved.Step == PermissionIndex + (_openPermission is null ? 0 : 1);

    internal void ConfigureImport( TourImportPreview preview ) => _import = preview;

    private string ImportBody => _import is { } preview ? UiText.Tour.ImportPreview( preview.Settings, preview.Drawings ) : "";

    internal Outcome CopyImport( bool prompt )
    {
        if ( _import is not { } preview )
        {
            return Outcome.Consumed;
        }

        var content = prompt ? UiText.Tour.ImportPrompt( preview.Command, preview.DryRunCommand ) : preview.Command;
        var run = _tour;

        return owner.WriteClipboardText( content, text => CompleteImportCopy( run, text ), UiText.Tour.ImportTitle );
    }

    private string CompleteImportCopy( TourRun run, UiText text )
    {
        if ( ReferenceEquals( _tour, run ) && ImportStep )
        {
            AnswerImport( );
        }

        return text.Tour.ImportCopied;
    }

    private void AnswerImport( )
    {
        ChangeTourCard( _saved with { ImportAnswered = true } );
    }

    internal string? ShowHideKey => _showHideKey?.Invoke( );

    internal int IntegrationParts => _integrationParts;

    internal bool ReadyStep => Touring && _saved.Step >= Steps.Length - 1;

    internal void ConfigureDesktop( Func<string?> getKey, int integrationParts )
    {
        _showHideKey = getKey;
        _integrationParts = integrationParts;
    }

    internal ImmutableArray<TourTaskVisual> ReadyKeys( string? showHide ) =>
    [
        new( UiText.Tour.ShowHideOverlay, showHide ?? UiText.Tour.Unbound, false ) { ShowCheck = false },
        ReadyKey( CommandNames.OpenCommandPalette ),
        ReadyKey( CommandNames.Undo )
    ];

    private TourTaskVisual ReadyKey( string command ) =>
        new( Commands.Get( command ).Label, Key( command ) ?? UiText.Tour.Unbound, false ) { ShowCheck = false };

    internal string IntegrationTitle( string? toggle ) => UiText.Tour.IntegrationProgress( _integrationParts + (toggle is null ? 0 : 1) );

    internal bool StartsAtLogin => _saved.BackgroundEnabled;

    internal string ReadyBody => StartsAtLogin ? UiText.Tour.ReadyAtLogin : UiText.Tour.ReadyBody;

    internal bool BackgroundStep => Touring && CanOfferBackground && _saved.Step == UiText.Tour.Steps.Length;

    private bool CanOfferBackground => _backgroundAvailable && !_saved.BackgroundAnswered && !HasCompleteIntegration;

    private bool HasCompleteIntegration => _integrationParts == TourText.IntegrationPartCount - 1 && ShowHideKey is not null;

    internal ImmutableArray<TourStep> Steps
    {
        get
        {
            var text = UiText.Tour;
            var background = CanOfferBackground;
            var import = CanOfferImport;
            var permission = _openPermission is not null;
            if ( !ReferenceEquals( _stepsText, text ) || _stepsBackground != background || _stepsImport != import || _stepsPermission != permission )
            {
                _stepsText = text;
                _stepsBackground = background;
                _stepsImport = import;
                _stepsPermission = permission;
                var setup = background ? text.Steps.Add( text.BackgroundStep ) : text.Steps;
                if ( permission )
                {
                    setup = setup.Add( new TourStep( text.PermissionTitle, [], true ) );
                }

                if ( import )
                {
                    setup = setup.Add( new TourStep( text.ImportTitle, [], true ) );
                }

                _steps = setup.Add( new TourStep( text.ReadyTitle, [], true ) );
            }

            return _steps;
        }
    }

    internal bool CanNavigate( KeyEvent key, bool pressed = true ) =>
        key.Pressed == pressed && key is { Repeat: false, Mods: Modifiers.None } &&
        CardShown && Quiet && !owner.Router.IsForwardingKey && owner.TemporaryEraser.HeldMode is null;

    internal bool CanAnswerBackground( KeyEvent key ) => BackgroundStep && CanNavigate( key ) && key.Key is KeyCode.Y or KeyCode.N;

    internal Outcome OpenIntegrationSettings( ) => owner.Chrome.OpenConfigurator( ConfiguratorSections.Background );

    internal Outcome AnswerBackground( bool enable )
    {
        if ( !BackgroundStep )
        {
            return Outcome.Consumed;
        }

        ChangeTourCard( _saved with { BackgroundAnswered = true, BackgroundEnabled = false } );
        Advance( _saved.Step );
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
