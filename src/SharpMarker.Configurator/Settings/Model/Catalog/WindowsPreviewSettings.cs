using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// What the Windows preview shows of the settings: the sections and settings it supports, the search results that lead to them, its own
/// help for the sections and capture settings it describes differently, and the hidden settings a reset keeps.
/// </summary>
internal static class WindowsPreviewSettings
{
    /// <summary>Whether the Windows preview shows a section: all but Background. Of the daemon's it shows only the update settings.</summary>
    internal static bool SectionSupported( string section ) => section != ConfiguratorSections.Background;

    /// <summary>Whether the Windows preview shows a setting: one it supports, of a section it shows.</summary>
    internal static bool SettingSupported( string section, string key ) => SectionSupported( section ) && KeySupported( section, key );

    /// <summary>
    /// Whether a search result leads to something the Windows preview shows: of Diagnostics only the section itself, a setting it shows, and
    /// a group that holds one.
    /// </summary>
    internal static bool SearchResultSupported( SearchResult result, ConfigSnapshot snapshot ) => SectionSupported( result.Section ) &&
        (result.Kind switch
        {
            _ when result.Section == ConfiguratorSections.Diagnostics => result.Kind == SearchKind.Section,
            SearchKind.Setting => SettingSupported( result.Section, result.Key ),
            SearchKind.Group => snapshot.Section( result.Section ).Any( row =>
                ConfiguratorSettings.HasRow( result.Section, row.Key ) && SettingSupported( result.Section, row.Key ) &&
                SettingsCatalog.Structure( result.Section, row.Key ).Group == result.Key ),
            _ => true
        });

    /// <summary>The Windows preview's own description of a section, for the sections it describes differently.</summary>
    internal static string? SectionDescription( string section, ConfiguratorText text ) => section switch
    {
        SettingsCatalogNames.Capture => text.Editor.WindowsCaptureDescription,
        SettingsCatalogNames.Logging => text.Diagnostics.WindowsLoggingHelp,
        ConfiguratorSections.Daemon => text.Editor.WindowsUpdatesDescription,
        _ => null
    };

    /// <summary>The Windows preview's own help for a setting it describes differently.</summary>
    internal static string? SettingHelp( string section, string key, EditorText text ) => section switch
    {
        SettingsCatalogNames.Capture => CaptureHelp( key, text ),
        ConfiguratorSections.Daemon => UpdateHelp( key, text ),
        _ => null
    };

    private static string? UpdateHelp( string key, EditorText text ) => key switch
    {
        "updateCheck" => text.WindowsUpdateCheckHelp,
        "updateNotify" => text.WindowsUpdateNotifyHelp,
        _ => null
    };

    private static string? CaptureHelp( string key, EditorText text ) => key switch
    {
        "enabled" => text.WindowsCaptureEnabledHelp,
        "screenshotDirectory" => text.WindowsCaptureDirectoryHelp,
        "filenameTemplate" => text.WindowsCaptureFilenameHelp,
        "pdfFilenameTemplate" => text.WindowsPdfFilenameHelp,
        "copyToClipboard" => text.WindowsCaptureClipboardHelp,
        _ => null
    };

    /// <summary>
    /// The reset of <paramref name="sections"/>, keeping each setting the Windows preview hides as <paramref name="original"/> has it, so a
    /// reset changes nothing the page does not show.
    /// </summary>
    internal static AppConfig PreserveHiddenSettings( AppConfig original, AppConfig reset, IEnumerable<string> sections )
    {
        foreach ( var section in sections )
        {
            var existing = SettingsJson.Serialize( original, section );
            var hidden = existing.Where( row => !SettingSupported( section, row.Key ) ).ToArray( );
            if ( hidden.Length == 0 )
            {
                continue;
            }

            var settings = SettingsJson.Serialize( reset, section );
            foreach ( var (key, value) in hidden )
            {
                settings[key] = value?.DeepClone( );
            }

            reset = SettingsJson.With( reset, section, settings );
        }

        return reset;
    }

    private static bool KeySupported( string section, string key ) => section switch
    {
        SettingsCatalogNames.Performance => key == "enableAntialiasing",
        SettingsCatalogNames.Capture => key is "enabled" or "screenshotDirectory" or "filenameTemplate" or "pdfFilenameTemplate" or
            "copyToClipboard" or "exitAfterCapture" or "ocrLanguages",
        ConfiguratorSections.Daemon => key.StartsWith( UpdateKeyPrefix, StringComparison.Ordinal ),
        ConfiguratorSections.Overlay => key == SettingsCatalogNames.PreferredOutputKey ||
            key != "multiMonitor" && SettingsCatalog.Structure( section, key ).Group != StructureNames.Monitors,
        _ => true
    };

    private const string UpdateKeyPrefix = "update";
}
