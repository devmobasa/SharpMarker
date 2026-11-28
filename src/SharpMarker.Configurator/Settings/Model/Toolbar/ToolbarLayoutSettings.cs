using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>One of the five on/off toolbar settings a layout can override: its model value, JSON key and the label its row shows.</summary>
internal sealed record LayoutSettingRow( ToolbarLayoutSetting Setting, string Key )
{
    internal string Label( ToolbarLayoutsText text ) => text.Settings[Setting];

    /// <summary>The description the shared setting has in the settings catalog.</summary>
    internal string Description( ConfiguratorText text ) => SettingsCatalog.Setting( ToolbarLayoutSettings.Section, Key, text ).Description;
}

/// <summary>
/// The names the "Shown in each layout" card, the items grid, the search and the defaults share. The five settings the card edits, and
/// <c>layoutOverrides</c>, are keys of the toolbar JSON object that the generic row builder, the defaults and the search must never treat
/// as a setting row of their own: the grid is their only editor.
/// </summary>
internal static class ToolbarLayoutSettings
{
    internal const string Section = "toolbar";

    internal const string OverridesKey = "layoutOverrides";

    internal const string ItemsKey = "hiddenItems";

    /// <summary>The five on/off settings, in the order the rows show them.</summary>
    internal static readonly ImmutableArray<LayoutSettingRow> Rows =
    [
        new( ToolbarLayoutSetting.Presets, "presets" ),
        new( ToolbarLayoutSetting.QuickColors, "quickColors" ),
        new( ToolbarLayoutSetting.History, "history" ),
        new( ToolbarLayoutSetting.ShortcutHints, "shortcutHints" ),
        new( ToolbarLayoutSetting.UseIcons, "useIcons" )
    ];

    /// <summary>Whether a key of a section's JSON object is a row of the generic builder, which the grid's settings and the overrides never are.</summary>
    internal static bool IsGenericRow( string section, string key ) =>
        !(section == Section && (key == OverridesKey || Rows.Any( row => row.Key == key )));

    /// <summary>Whether the key is the toolbar's hidden-items list, whose row the items grid fills and whose marker counts every layout.</summary>
    internal static bool IsItemsRow( string section, string key ) => section == Section && key == ItemsKey;
}
