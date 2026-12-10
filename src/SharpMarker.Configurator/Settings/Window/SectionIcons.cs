using Avalonia.Media;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>Original line glyphs on a 16-unit grid. Geometry is parsed only after the platform has started.</summary>
internal static class SectionIcons
{
    private const string ChangedPath = "M 8 3 V 13 M 3.7 5.5 L 12.3 10.5 M 3.7 10.5 L 12.3 5.5";

    private const string FallbackPath = "M 3.5 8 H 3.51 M 8 8 H 8.01 M 12.5 8 H 12.51";

    private static readonly Dictionary<string, string> Paths = new( StringComparer.Ordinal )
    {
        [UiLanguageNames.Section] = "M 2.5 3.5 H 13.5 V 12.5 H 2.5 Z M 6 3.5 V 12.5",
        [ConfiguratorSections.Overlay] = "M 8 2.5 L 14 5.5 L 8 8.5 L 2 5.5 Z M 2 8.5 L 8 11.5 L 14 8.5",
        [SettingsCatalogNames.Toolbar] = "M 2.5 6 H 13.5 V 10 H 2.5 Z M 5 8 H 5.01 M 8 8 H 8.01 M 11 8 H 11.01",
        [ConfiguratorSections.ClickHighlight] = "M 13.5 8 A 5.5 5.5 0 1 1 2.5 8 A 5.5 5.5 0 1 1 13.5 8 Z M 8 7.5 V 8.5",
        [ConfiguratorSections.InputHud] = "M 3 3 H 13 V 13 H 3 Z M 5.5 7 V 10 H 10.5 V 7",
        [SettingsCatalogNames.Passthrough] = "M 3.5 2 L 12.5 8 L 8.5 8.5 L 6.5 13 Z",
        [RenderProfileNames.Section] = "M 8 2.5 A 5.5 5.5 0 1 1 8 13.5 A 5.5 5.5 0 1 1 8 2.5 Z M 8 2.5 V 13.5 M 10 3.5 V 12.5 M 12 5 V 11",
        [SettingsCatalogNames.Drawing] = "M 3 10.5 L 10.5 3 L 13 5.5 L 5.5 13 L 2.5 13.5 Z M 9 4.5 L 11.5 7",
        [SettingsCatalogNames.Tablet] = "M 2 4 H 14 V 12 H 2 Z M 4.5 6.5 H 11.5 V 9.5 H 4.5 Z",
        [ConfiguratorSections.Presets] =
            "M 2.5 2.5 H 6.5 V 6.5 H 2.5 Z M 9.5 2.5 H 13.5 V 6.5 H 9.5 Z M 2.5 9.5 H 6.5 V 13.5 H 2.5 Z M 9.5 9.5 H 13.5 V 13.5 H 9.5 Z",
        [ConfiguratorSections.Boards] = "M 2.5 3 H 13.5 V 10 H 2.5 Z M 8 10 V 13.5 M 5 13.5 H 11",
        [SettingsCatalogNames.Capture] = "M 2.5 6 V 2.5 H 6 M 10 2.5 H 13.5 V 6 M 13.5 10 V 13.5 H 10 M 6 13.5 H 2.5 V 10",
        [SettingNames.Pdf] = "M 4 2.5 H 9 L 12 5.5 V 13.5 H 4 Z M 9 2.5 V 5.5 H 12 M 6 8 H 10 M 6 10.5 H 9",
        [ConfiguratorSections.Keybindings] = "M 2 4.5 H 14 V 11.5 H 2 Z M 4.5 7 H 4.51 M 8 7 H 8.01 M 11.5 7 H 11.51 M 5 9.5 H 11",
        [SettingNames.Session] = "M 3 2.5 H 11 L 13 4.5 V 13.5 H 3 Z M 5 2.5 V 6 H 10 V 2.5 M 5.5 13.5 V 9 H 10.5 V 13.5",
        [ToggleShortcut.Section] = "M 8 2 V 7.5 M 4.5 4 A 5.5 5.5 0 1 0 11.5 4",
        [ConfiguratorSections.Background] = "M 2.5 2.5 H 10 V 10 H 2.5 Z M 10 6 H 13.5 V 13.5 H 6 V 10",
        [SettingsCatalogNames.Performance] = "M 2.5 12 A 6 6 0 1 1 13.5 12 Z M 8 10 L 11 5.5 M 4.5 8 H 4.51 M 7 5 H 7.01",
        [SettingsCatalogNames.Logging] = "M 3 4 H 13 M 3 8 H 11 M 3 12 H 8",
        [ConfiguratorSections.Diagnostics] = "M 2 8 H 5 L 7 3 L 9 13 L 11 8 H 14",
        [ConfiguratorSections.WhatsNew] = "M 8 2 L 9.5 6.5 L 14 8 L 9.5 9.5 L 8 14 L 6.5 9.5 L 2 8 L 6.5 6.5 Z"
    };

    private static readonly Dictionary<string, Geometry> Parsed = new( StringComparer.Ordinal );

    private static readonly Lazy<Geometry> ChangedGeometry = new( static ( ) => Geometry.Parse( ChangedPath ) );

    private static readonly Lazy<Geometry> FallbackGeometry = new( static ( ) => Geometry.Parse( FallbackPath ) );

    internal static Geometry Changed => ChangedGeometry.Value;

    internal static Geometry For( string section )
    {
        if ( !Paths.TryGetValue( section, out var path ) )
        {
            return FallbackGeometry.Value;
        }

        if ( !Parsed.TryGetValue( section, out var geometry ) )
        {
            geometry = Geometry.Parse( path );
            Parsed.Add( section, geometry );
        }

        return geometry;
    }
}
