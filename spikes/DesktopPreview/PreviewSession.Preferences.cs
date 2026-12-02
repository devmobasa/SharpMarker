using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Rendering;
using SharpMarker.Services.Styles;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// The Mac host runs the shared engine with the Linux defaults and its own profile. It has no daemon and hides the passthrough chip,
/// which a click-through Mac window could not receive. Those fixed values are never written back over what the profile authored.
/// </summary>
internal sealed partial class PreviewSession
{
    internal PreviewSessionProfile Profile { get; }

    internal PreviewPreferences Preferences => Profile.Preferences;

    /// <summary>A preference write the engine asked for, prepared by the panel's profile and run on its ordered worker.</summary>
    internal event Action<PreviewSettingsChange>? SettingsChanged;

    internal event Action? PassthroughChanged;

    private bool _passthrough;

    private bool _drawingKeyboard;

    /// <summary>Installs a restored profile in the running engine, keeping the drawing, history and tools.</summary>
    internal void ApplyPreferences( PreviewPreferences preferences )
    {
        CheckOwner( );
        Profile.Preferences = preferences;
        Apply( Configure( Controller, preferences ) );
        DrawingChanged?.Invoke( );
    }

    /// <summary>The engine enters or leaves its passthrough so that the Mac window mode and the engine agree.</summary>
    internal void SetPassthrough( bool passes )
    {
        CheckOwner( );
        if ( Controller.Passthrough != passes )
        {
            Execute( CommandNames.TogglePassthrough );
        }
        else if ( passes && !Controller.PassingThrough )
        {
            // Drawing while passing through stops, so clicks reach other apps again.
            Execute( CommandNames.PassthroughDrawToggle );
        }
    }

    private InteractionController CreateController( PreviewPreferences preferences, TimeProvider time, SkiaTextLayoutEngine text, Size2 size,
        Session? session )
    {
        var uiText = Profile.TextFor( preferences.Authored );
        var controller = new InteractionController( Effective( preferences.Authored ), time, text, size, session, uiText: uiText );

        Configure( controller, preferences, uiText );
        controller.ConfigureLogFolder( _links.LogFolder );
        controller.DirectCapture = ScreenCapture is not null || HasDisplayCapture;
        if ( Display.DisplayCapture is not null )
        {
            controller.CaptureCommandRefusal = Display.DisplayCaptureRefusal;
        }

        return controller;
    }

    private Outcome Configure( InteractionController controller, PreviewPreferences preferences, UiText? text = null )
    {
        controller.PassthroughSupported = true;
        var configured = controller.ApplyConfiguration( Effective( preferences.Authored ), text ?? Profile.TextFor( preferences.Authored ) );

        controller.RestoreToolbar( preferences.Toolbar );
        controller.ConfigureOverlayPreferences( preferences.Overlay );
        controller.ConfigureStyleLibrary( true );
        controller.ConfigureStyles( preferences.Styles.Presets, preferences.Styles.Palettes, preferences.Styles.Slots );

        if ( preferences.Onboarding is { } onboarding )
        {
            configured = configured.Combine( controller.ConfigureOnboarding( onboarding ) );
        }

        // As on Linux, the loaded profile owns reconciled overlay choices; all other cleanup effects still run.
        return configured with { Effects = [.. configured.Effects.Where( effect => effect is not SaveOverlayPreferences )] };
    }

    internal static AppConfig Effective( AppConfig authored ) => authored with
    {
        Daemon = authored.Daemon with { Enabled = false, UpdateCheck = false },
        Passthrough = authored.Passthrough with { Chip = PassthroughChip.Hidden, Notice = false }
    };

    /// <summary>The engine's settings with this host's fixed values replaced by what the profile authored.</summary>
    private AppConfig Authored( AppConfig effective )
    {
        var authored = Preferences.Authored;

        return effective with
        {
            Daemon = authored.Daemon,
            Passthrough = effective.Passthrough with { Chip = authored.Passthrough.Chip, Notice = authored.Passthrough.Notice }
        };
    }

    /// <summary>Settings effects; true when the effect was one of them.</summary>
    private bool ApplyPreferenceEffect( Effect effect )
    {
        switch ( effect )
        {
            case SaveOnboarding onboarding:
                Profile.Preferences = Preferences with { Onboarding = onboarding.Document };
                SettingsChanged?.Invoke( new PreviewOnboardingChange( onboarding.Document ) );

                return true;
            case SaveToolbar toolbar:
                Profile.Preferences = Preferences with { Toolbar = toolbar.Config };
                SettingsChanged?.Invoke( new PreviewToolbarChange( toolbar.Config ) );

                return true;
            case SaveOverlayPreferences overlay:
                Profile.Preferences = Preferences with { Overlay = overlay.Preferences };
                SettingsChanged?.Invoke( new PreviewOverlayChange( overlay.Preferences ) );

                return true;
            case SaveConfiguration changed:
                SaveAuthored( changed.Config );

                return true;
            case ChangeInterfaceLanguage language:
                ChangeLanguage( language.Config );

                return true;
            case SaveStyleLibrary styles:
                SaveStyles( styles );

                return true;
            default:
                return false;
        }
    }

    private void SaveAuthored( AppConfig effective )
    {
        var authored = Authored( effective );
        Profile.Preferences = Preferences with { Authored = authored };
        SettingsChanged?.Invoke( new PreviewConfigChange( authored ) );

        // A change to a value this host keeps fixed is put back in the running engine and explained.
        if ( !KeepsFixedValues( effective ) )
        {
            ApplyAuthored( );
            Controller.Tell( FixedSettingNotice );
        }
    }

    /// <summary>
    /// Installs the authored settings in the running engine. Applying settings installs their toolbar, so the toolbar the owner arranged
    /// since, such as its layout and position, is put back; restoring it does not write it again.
    /// </summary>
    private void ApplyAuthored( )
    {
        CheckOwner( );
        var toolbar = Controller.State.Toolbar;
        Apply( Controller.ApplyConfiguration( Effective( Preferences.Authored ), Profile.TextFor( Preferences.Authored ) ) );
        Controller.RestoreToolbar( toolbar );
    }

    private static bool KeepsFixedValues( AppConfig effective )
    {
        var fixedValues = Effective( effective );

        return effective.Daemon == fixedValues.Daemon && effective.Passthrough == fixedValues.Passthrough;
    }

    private static string FixedSettingNotice => $"The daemon and the passthrough chip are not available in {PreviewBuild.BuildName}.";

    private void ChangeLanguage( AppConfig effective )
    {
        SaveAuthored( effective );
        ApplyAuthored( );
    }

    private void SaveStyles( SaveStyleLibrary styles )
    {
        var library = new StyleLibrary( StyleLibrary.CurrentSchemaVersion, styles.Presets, styles.Palettes ) { Slots = styles.Slots };
        Profile.Preferences = Preferences with { Styles = library };
        SettingsChanged?.Invoke( new PreviewStylesChange( library ) );
    }

    /// <summary>Observes effective pointer ownership and pending keyboard acquisition after each applied outcome.</summary>
    private void ObservePassthrough( )
    {
        if ( _passthrough == Controller.PassingThrough && _drawingKeyboard == Controller.DrawingKeyboard )
        {
            return;
        }

        _passthrough = Controller.PassingThrough;
        _drawingKeyboard = Controller.DrawingKeyboard;
        PassthroughChanged?.Invoke( );
    }
}

internal abstract record PreviewSettingsChange;

internal sealed record PreviewToolbarChange( ToolbarConfig Toolbar ) : PreviewSettingsChange;

internal sealed record PreviewOverlayChange( OverlayPreferences Overlay ) : PreviewSettingsChange;

internal sealed record PreviewConfigChange( AppConfig Authored ) : PreviewSettingsChange;

internal sealed record PreviewStylesChange( StyleLibrary Styles ) : PreviewSettingsChange;

internal sealed record PreviewOnboardingChange( OnboardingDocument Document ) : PreviewSettingsChange;
