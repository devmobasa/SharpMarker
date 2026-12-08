using Avalonia.Platform;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal sealed class PreviewSessionProfile( PreviewSession session, IPlatformSettings? platform, Func<string, string?> readEnvironment )
{
    private static readonly string[] Languages = [UiLanguageNames.English, UiLanguageNames.SimplifiedChinese];

    internal PreviewPreferences Preferences { get; set; } = PreviewPreferences.Defaults;

    internal Func<bool>? OverlayShowing { get; set; }

    internal string? RegisteredToggle { get; set; }

    internal string? ReadRegisteredToggle( ) => RegisteredToggle;

    internal Outcome ConfigureOnboarding( InteractionController controller, OnboardingDocument onboarding )
    {
        Action? allow = session.ScreenCapture is { HasAccess: false } ? ( ) => _ = session.OpenCaptureSettingsAsync( ) : null;
        controller.ConfigureTourPermission( allow );

        return controller.ConfigureOnboarding( onboarding, showing: OverlayShowing?.Invoke( ) ?? true, showHideKey: ReadRegisteredToggle );
    }

    internal event Action? LanguageChanged;

    internal static AppConfig Effective( AppConfig authored ) => authored with
    {
        Daemon = authored.Daemon with { Enabled = false, UpdateCheck = false },
        Passthrough = authored.Passthrough with { Chip = PassthroughChip.Hidden, Notice = false }
    };

    /// <summary>The engine's settings with this host's fixed values replaced by what the profile authored.</summary>
    internal AppConfig Authored( AppConfig effective )
    {
        var authored = Preferences.Authored;

        return effective with
        {
            Daemon = authored.Daemon,
            Passthrough = effective.Passthrough with { Chip = authored.Passthrough.Chip, Notice = authored.Passthrough.Notice }
        };
    }

    internal UiText TextFor( AppConfig config )
    {
        var preferred = platform?.PreferredApplicationLanguage;
        var environment = UiLanguageEnvironment.Read( readEnvironment ) with { PreferredApplicationLanguage = preferred };
        var language = UiLanguages.Resolve( config.Ui.Language, environment, Languages ).Language;

        return language == UiLanguageNames.SimplifiedChinese ? UiText.SimplifiedChinese : UiText.English;
    }

    internal void FollowPlatformLanguage( )
    {
        if ( platform is not null )
        {
            platform.PreferredApplicationLanguageChanged += PlatformLanguageChanged;
        }
    }

    internal void StopFollowingPlatformLanguage( )
    {
        if ( platform is not null )
        {
            platform.PreferredApplicationLanguageChanged -= PlatformLanguageChanged;
        }
    }

    private void PlatformLanguageChanged( object? sender, EventArgs args )
    {
        var text = TextFor( Preferences.Authored );
        if ( text.Language == session.Controller.UiText.Language )
        {
            return;
        }

        session.CheckOwner( );
        session.Apply( session.Controller.ApplyInterfaceLanguage( text ) );
        LanguageChanged?.Invoke( );
    }
}
