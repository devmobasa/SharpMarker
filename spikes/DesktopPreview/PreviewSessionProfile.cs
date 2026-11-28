using Avalonia.Platform;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal sealed class PreviewSessionProfile( PreviewSession session, IPlatformSettings? platform, Func<string, string?> readEnvironment )
{
    private static readonly string[] Languages = [UiLanguageNames.English, UiLanguageNames.SimplifiedChinese];

    internal PreviewPreferences Preferences { get; set; } = PreviewPreferences.Defaults;

    internal event Action? LanguageChanged;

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
