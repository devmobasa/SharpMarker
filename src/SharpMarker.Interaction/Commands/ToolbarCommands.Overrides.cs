using SharpMarker.Config;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Commands;

/// <summary>
/// The edits of the settings × layouts grids. A cell sets one layout's value, a row sets every layout's, and the config folds the result
/// itself, so what is saved is the shared values plus only the overrides that differ; see <see cref="ToolbarConfig.WithValueIn" />.
/// </summary>
internal sealed partial class ToolbarCommands
{
    internal Outcome EditGrid( string action, string value )
    {
        var toolbar = State.Toolbar;

        return action switch
        {
            ToolbarGridNames.CellAction => ConfigureToolbar( WithCellToggled( toolbar, value ) ),
            ToolbarGridNames.RowAction => ConfigureToolbar( WithRowToggled( toolbar, value ) ),
            ToolbarGridNames.ItemCellAction => ConfigureToolbar( WithItemCellToggled( toolbar, value ) ),
            ToolbarGridNames.ItemRowAction => ConfigureToolbar( toolbar.WithItemRowToggled( value ) ),
            _ => Outcome.Consumed
        };
    }

    /// <summary>One setting in one layout, switched; the value reads "icons:Simple".</summary>
    private static ToolbarConfig WithCellToggled( ToolbarConfig toolbar, string value )
    {
        if ( !ToolbarGridNames.TryParseCell( value, out var token, out var layout ) || SettingOf( token ) is not { } setting )
        {
            return toolbar;
        }

        return toolbar.WithValueIn( layout, setting, !toolbar.ValueIn( layout, setting ) );
    }

    private static ToolbarConfig WithRowToggled( ToolbarConfig toolbar, string token )
    {
        if ( SettingOf( token ) is not { } setting )
        {
            return toolbar;
        }

        return toolbar.WithRowToggled( setting );
    }

    /// <summary>One item in one layout, shown or hidden; the value reads "tool.pen:Simple".</summary>
    private static ToolbarConfig WithItemCellToggled( ToolbarConfig toolbar, string value )
    {
        if ( !ToolbarGridNames.TryParseCell( value, out var id, out var layout ) )
        {
            return toolbar;
        }

        return toolbar.WithItemShownIn( layout, id, !toolbar.ShownIn( layout, id ) );
    }

    internal static ToolbarLayoutSetting? SettingOf( string token ) => token switch
    {
        TokenNames.Icons => ToolbarLayoutSetting.UseIcons,
        TokenNames.Keys => ToolbarLayoutSetting.ShortcutHints,
        TokenNames.Colors => ToolbarLayoutSetting.QuickColors,
        TokenNames.Presets => ToolbarLayoutSetting.Presets,
        TokenNames.History => ToolbarLayoutSetting.History,
        _ => null
    };
}
