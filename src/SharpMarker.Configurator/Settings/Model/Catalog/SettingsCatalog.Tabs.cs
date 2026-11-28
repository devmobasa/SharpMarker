using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// The tabs the longest pages are split into, their cards grouped by what they are for. Overlay holds more than seventy settings: how it
/// opens and the monitors it covers, the status bar and badges, the zoom pill, the palette and Help, and presenting. Drawing holds more
/// than fifty: ink and text, shapes and the eraser, history and replays, and the drag tools. Toolbar is long for its items grid and order
/// editor: its look, its contents, and where it sits.
/// </summary>
internal static partial class SettingsCatalog
{
    private static readonly Dictionary<string, (string Tab, string[] Groups)[]> PageTabs = new( StringComparer.Ordinal )
    {
        [ConfiguratorSections.Overlay] =
        [
            (SettingsTabNames.Opening, [StructureNames.Opening, StructureNames.Monitors, StructureNames.General, StructureNames.Advanced]),
            (SettingsTabNames.Status, [StructureNames.Status, StructureNames.Badges, StructureNames.StatusLook]),
            (SettingsTabNames.Zoom, [StructureNames.Zoom]),
            (SettingsTabNames.Palette, [StructureNames.Menus, StructureNames.Messages, StructureNames.Help]),
            (SettingsTabNames.Presenting, [StructureNames.Presenter, StructureNames.Spotlight, StructureNames.Laser])
        ],
        [SettingsCatalogNames.Drawing] =
        [
            (SettingsTabNames.Ink, [StructureNames.Ink, StructureNames.Text]),
            (SettingsTabNames.Shapes, [StructureNames.Shapes, StructureNames.Eraser, StructureNames.Recognition]),
            (SettingsTabNames.History, [StructureNames.History, StructureNames.Replay]),
            (SettingsTabNames.Drag, [StructureNames.Gestures])
        ],
        [SettingsCatalogNames.Toolbar] =
        [
            (SettingsTabNames.Appearance, [StructureNames.Appearance]),
            (SettingsTabNames.Contents, [StructureNames.Contents]),
            (SettingsTabNames.Position, [StructureNames.Position])
        ]
    };

    private static readonly Dictionary<string, ImmutableArray<string>> PageTabIds = TabIdsByPage( );

    private static Dictionary<string, ImmutableArray<string>> TabIdsByPage( )
    {
        var ids = new Dictionary<string, ImmutableArray<string>>( StringComparer.Ordinal );
        foreach ( var (section, tabs) in PageTabs )
        {
            ids[section] = [.. tabs.Select( entry => entry.Tab )];
        }

        return ids;
    }

    /// <summary>The tabs a section's page is split into, in order; none for a page shown whole.</summary>
    internal static ImmutableArray<string> TabsOf( string section ) => PageTabIds.GetValueOrDefault( section, [] );

    /// <summary>
    /// The tab of a section's page that holds a card, or none for a page shown whole. A card no tab names, as a setting added later would
    /// bring, goes to the first tab rather than nowhere.
    /// </summary>
    internal static string? TabOf( string section, string group )
    {
        if ( !PageTabs.TryGetValue( section, out var tabs ) )
        {
            return null;
        }

        foreach ( var (tab, groups) in tabs )
        {
            if ( groups.Contains( group ) )
            {
                return tab;
            }
        }

        return tabs[0].Tab;
    }
}
