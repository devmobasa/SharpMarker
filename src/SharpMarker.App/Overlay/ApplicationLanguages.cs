using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.Rendering;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.App;

/// <summary>One language's complete daemon and overlay text, selected atomically at startup and reload.</summary>
internal sealed record ApplicationText(
    UiText Runtime, TrayText Tray, ServiceText Services, SessionFailureText Sessions, SettingsWriteText Settings, DoctorText Report,
    WayscriberText Wayscriber, CliText Cli );

internal sealed record ApplicationLanguageSelection( UiLanguageResolution Resolution, ApplicationText Text );

/// <summary>
/// Resolves only complete catalogue factories, so a language cannot supply overlay text without its daemon areas. The glyph probe says
/// whether the system's fonts draw a character, which decides whether the Chinese interface warns that its fonts are missing.
/// </summary>
internal sealed class ApplicationLanguages(
    IReadOnlyDictionary<string, Func<ApplicationText>> catalogues, Func<UiLanguageEnvironment> environment, Func<int, bool>? containsGlyph = null )
{
    internal static ApplicationLanguages Shipped { get; } = new(
        new Dictionary<string, Func<ApplicationText>>
        {
            [UiLanguageNames.English] = CreateEnglish,
            [UiLanguageNames.SimplifiedChinese] = CreateSimplifiedChinese
        },
        static ( ) => UiLanguageEnvironment.Read( Environment.GetEnvironmentVariable ) );

    internal Func<int, bool> ContainsGlyph { get; } = containsGlyph ?? InterfaceFontCoverage.ContainsGlyph;

    internal ApplicationLanguageSelection Resolve( string? setting )
    {
        var resolution = UiLanguages.Resolve( setting, environment( ), catalogues.Keys.ToArray( ) );
        var text = catalogues[resolution.Language]( );

        return new( resolution, text );
    }

    internal ApplicationLanguages ForLaunch( string? language )
    {
        if ( language is null )
        {
            return this;
        }

        return new( catalogues, ( ) => environment( ) with { Override = language }, ContainsGlyph );
    }

    private static ApplicationText CreateEnglish( ) => new( UiText.English, TrayText.English, ServiceText.English,
        new EnglishSessionFailureText( ), new EnglishSettingsWriteText( ), new EnglishDoctorText( ), new EnglishWayscriberText( ), new EnglishCliText( ) );

    private static ApplicationText CreateSimplifiedChinese( ) => new( UiText.SimplifiedChinese, new SimplifiedChineseTrayText( ),
        new SimplifiedChineseServiceText( ), new SimplifiedChineseSessionFailureText( ), new SimplifiedChineseSettingsWriteText( ),
        new SimplifiedChineseDoctorText( ), new SimplifiedChineseWayscriberText( ), new SimplifiedChineseCliText( ) );
}
