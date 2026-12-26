using Wayscriber.Config;
using Wayscriber.Interaction.Names;
using Wayscriber.Interaction.Widgets;

namespace Wayscriber.Interaction.Chrome;

internal sealed partial class ToolbarPopupSurface
{
    /// <summary>A layout's column heading; the current layout's is highlighted, as are the cells under it.</summary>
    private Caption ColumnHead( ToolbarConfig toolbar, ToolbarLayout layout, float width ) =>
        new( ToolbarGridNames.HeadPrefix + layout )
        {
            Label = App.UiText.Popup.Layouts[layout],
            Centered = true,
            Current = layout == toolbar.Layout,
            PreferredWidth = width
        };

    /// <summary>The cell of a layout that does not have the item: a muted dash that takes no focus.</summary>
    private static Caption AbsentCell( ToolbarConfig toolbar, string id, ToolbarLayout layout, float width ) =>
        new( ToolbarGridNames.ItemAbsentPrefix + id + ':' + layout )
        {
            Label = ToolbarGridNames.Absent,
            Centered = true,
            Enabled = false,
            Current = layout == toolbar.Layout,
            PreferredWidth = width
        };
}
