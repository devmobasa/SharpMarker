using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// What the two grids show and count, with no UI: which rows differ from the defaults, which items are hidden where, and the reset that
/// clears every hidden list.
/// </summary>
internal static class ToolbarGridModel
{
    private static readonly ToolbarConfig Defaults = new( );

    /// <summary>Whether any layout shows the setting differently from the default of the shared setting.</summary>
    internal static bool IsRowModified( ToolbarConfig toolbar, LayoutSettingRow row ) =>
        ToolbarConfig.GridLayouts.Any( layout => toolbar.ValueIn( layout, row.Setting ) != Defaults.Shared( row.Setting ) );

    /// <summary>The grid rows that differ from the defaults, each counted once however many layouts differ.</summary>
    internal static int ModifiedRows( ToolbarConfig toolbar ) => ToolbarLayoutSettings.Rows.Count( row => IsRowModified( toolbar, row ) );

    /// <summary>Whether any layout hides any id, including ids no item has: what makes the hidden-items row differ from its default.</summary>
    internal static bool IsAnyHidden( ToolbarConfig toolbar ) => ToolbarConfig.GridLayouts.Any( layout => !toolbar.HiddenIn( layout ).IsEmpty );

    /// <summary>How many of the layout's own items it hides.</summary>
    internal static int HiddenCount( ToolbarConfig toolbar, ToolbarLayout layout ) =>
        toolbar
            .HiddenIn( layout )
            .Count( id => ToolbarCatalog.InLayout( layout, id ) );

    /// <summary>Whether some layout hides one of its items, which is when Show all has something to do.</summary>
    internal static bool HasHiddenItems( ToolbarConfig toolbar ) => ToolbarConfig.GridLayouts.Any( layout => HiddenCount( toolbar, layout ) > 0 );

    /// <summary>The summary beside Show all: nothing hidden, how many in the one layout that hides items, or that several do.</summary>
    internal static string Summary( ToolbarConfig toolbar, ConfiguratorText text )
    {
        var hiding = ToolbarConfig
            .GridLayouts
            .Where( layout => HiddenCount( toolbar, layout ) > 0 )
            .ToImmutableArray( );

        if ( hiding.IsEmpty )
        {
            return text.ToolbarLayouts.NoneHidden;
        }

        if ( hiding.Length > 1 )
        {
            return text.ToolbarLayouts.SeveralHidden;
        }

        return text.ToolbarLayouts.HiddenIn( HiddenCount( toolbar, hiding[0] ), text.ConfigurationChoices.ToolbarLayouts[hiding[0]] );
    }

    /// <summary>The toolbar with nothing hidden anywhere, the unknown ids included: the default of the hidden-items row.</summary>
    internal static ToolbarConfig WithItemsReset( ToolbarConfig toolbar )
    {
        var reset = toolbar with { HiddenItems = [] };
        foreach ( var layout in ToolbarConfig.GridLayouts )
        {
            reset = reset.WithHiddenOverride( layout, null );
        }

        return reset;
    }
}
