using SharpMarker.Config;

namespace SharpMarker.Interaction.Names;

/// <summary>
/// The commands, ids and texts of the toolbar's settings × layouts grids: the four per-layout settings in the Settings pane and the items in
/// Customize. A cell command names the setting or item and the layout ("cell:presets:Simple"); a row command names only the setting or item.
/// </summary>
internal static class ToolbarGridNames
{
    internal const string CellAction = "cell";

    internal const string RowAction = "row";

    internal const string ItemCellAction = "item-cell";

    internal const string ItemRowAction = "item-row";

    internal const string PreferencesHeader = "preferences";

    /// <summary>The Settings pane's heading over the overlay switches, which Tab and Shift+Tab reach the click highlights from.</summary>
    internal const string OverlayHeader = "overlay-preferences";


    internal const string HeadRow = "grid-head";

    internal const string HeadPrefix = "head:";

    internal const string ShownIn = "grid-shown-in";


    internal const string Absent = "—";

    internal const string SettingRowPrefix = "setting-row:";

    internal const string SettingLabelPrefix = "setting-label:";

    internal const string SettingCellPrefix = "setting:";

    internal const string ItemCellPrefix = "cell:";

    internal const string ItemAbsentPrefix = "dash:";


    internal static bool IsGridAction( string action ) => action is CellAction or RowAction or ItemCellAction or ItemRowAction;

    internal static string CellCommand( string token, ToolbarLayout layout ) => CellAction + ':' + token + ':' + layout;

    internal static string RowCommand( string token ) => RowAction + ':' + token;

    internal static string ItemCellCommand( string id, ToolbarLayout layout ) => ItemCellAction + ':' + id + ':' + layout;

    internal static string ItemRowCommand( string id ) => ItemRowAction + ':' + id;

    /// <summary>The layout a cell command ends with, and the setting token or item id before it.</summary>
    internal static bool TryParseCell( string value, out string key, out ToolbarLayout layout )
    {
        var colon = value.LastIndexOf( ':' );
        key = colon > 0 ? value[..colon] : value;
        layout = default;

        return colon > 0 && Enum.TryParse( value[(colon + 1)..], out layout );
    }
}
