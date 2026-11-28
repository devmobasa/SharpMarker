using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

internal static class ConfiguratorLanguage
{
    internal static ConfiguratorText Startup( string? handedOff, string? configPath = null, AppPaths? paths = null )
    {
        var setting = handedOff;
        if ( setting is null )
        {
            setting = new ConfigurationStore( paths ?? new AppPaths( ), configPath ).Load( ).Config.Ui.Language;
        }

        return Resolve( setting );
    }

    internal static ConfiguratorText Resolve( string setting, UiLanguageEnvironment? environment = null )
    {
        return ConfiguratorLanguages.Shipped.Resolve( setting, environment ?? UiLanguageEnvironment.Read( Environment.GetEnvironmentVariable ) );
    }

    /// <summary>English fallback retains the user's culture; explicit catalogue cultures reach both Avalonia shaping paths.</summary>
    internal static void ApplyCulture( string language, CultureInfo? original = null, CultureInfo? originalUi = null )
    {
        if ( language == UiLanguageNames.English )
        {
            if ( original is not null && originalUi is not null )
            {
                CultureInfo.CurrentCulture = original;
                CultureInfo.CurrentUICulture = originalUi;
            }

            return;
        }

        var culture = CultureInfo.GetCultureInfo( language );
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
