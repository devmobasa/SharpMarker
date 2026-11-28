using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>Control names on the Toolbar page: the items grid, the order editor and the "Shown in each layout" grid.</summary>
internal static class ToolbarNames
{
    internal const string Scale = "scale";

    internal const string ScaleSetting = "toolbar.scale";

    internal const decimal ScaleStep = 0.1m;

    internal const string ShowAll = "toolbar_hiddenItems";

    internal const string Restore = "toolbar_itemOrder";

    internal const string OrderList = "toolbar_itemOrder_list";

    internal const string Unknown = "toolbar_unknown_items";

    internal const string ItemsPrefix = "toolbar_items_";

    internal const string LayoutsPrefix = "toolbar_layouts_";

    internal const string HeaderInfix = "header_";

    internal const string CurrentSuffix = "_current";

    internal const string AbsentSuffix = "_absent";

    /// <summary>The name of a row of the items grid, from the item's command ID.</summary>
    internal static string ItemRow( string id ) => ItemsPrefix + NameParts.Underscored( id );

    /// <summary>The name of a row of the "Shown in each layout" grid, from the row's key.</summary>
    internal static string LayoutRow( string key ) => LayoutsPrefix + key;

    /// <summary>The name of a layout as a part of a name.</summary>
    internal static string LayoutKey( ToolbarLayout layout ) => layout.ToString( ).ToLowerInvariant( );

    /// <summary>The name of the check box where a row and a layout meet, from the row's name.</summary>
    internal static string Cell( string row, ToolbarLayout layout ) => row + NameParts.Separator + LayoutKey( layout );

    /// <summary>The name of a layout's column header in the grid that names its controls with a prefix.</summary>
    internal static string Header( string prefix, ToolbarLayout layout ) => prefix + HeaderInfix + LayoutKey( layout );

    /// <summary>The name of the mark in a header that says the layout is the current one.</summary>
    internal static string Current( string prefix, ToolbarLayout layout ) => Header( prefix, layout ) + CurrentSuffix;

    /// <summary>The name of the mark in a cell whose layout has no such item.</summary>
    internal static string Absent( string cell ) => cell + AbsentSuffix;
}
