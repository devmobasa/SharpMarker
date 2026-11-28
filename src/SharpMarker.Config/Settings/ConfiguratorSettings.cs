namespace SharpMarker.Config;

/// <summary>Setting rows exposed by the companion, derived from the generated schema metadata without serializing configuration.</summary>
public static class ConfiguratorSettings
{
    private static readonly HashSet<(string Section, string Key)> RowKeys = ReadFields( );

    public static bool HasRow( string section, string key ) => RowKeys.Contains( (section, key) );

    /// <summary>Whether the key is the monitors' roles and the toolbar's monitor, which the Overlay page's Monitors card edits as one.</summary>
    public static bool IsMonitorsCard( string section, string key ) => section == LocalNames.Overlay && key == LocalNames.Monitors;

    private static HashSet<(string Section, string Key)> ReadFields( ) => ConfigJson.Default.AppConfig.Properties
        .Where( section => section.Get is not null )
        .SelectMany( section => ConfigJson.Default.GetTypeInfo( section.PropertyType )!.Properties
                .Where( property => property.Get is not null && IsSettingRow( section.Name, property.Name ) )
                .Select( property => (section.Name, property.Name) ) )
        .ToHashSet( );

    private static bool IsSettingRow( string section, string key )
    {
        if ( section == ConfiguratorSections.Keybindings )
        {
            return false;
        }

        if ( section == ConfiguratorSections.Boards && key == PropertyNames.Templates )
        {
            return false;
        }

        // The monitors' roles and the toolbar's monitor have the Overlay page's Monitors card; Use several monitors is the switch.
        if ( IsMonitorsCard( section, key ) )
        {
            return false;
        }

        return !(section == LocalNames.Toolbar && key == LocalNames.LayoutOverrides);
    }
}

file static class LocalNames
{
    internal const string Monitors = "monitors";

    internal const string Overlay = "overlay";

    internal const string Toolbar = "toolbar";

    internal const string LayoutOverrides = "layoutOverrides";
}
