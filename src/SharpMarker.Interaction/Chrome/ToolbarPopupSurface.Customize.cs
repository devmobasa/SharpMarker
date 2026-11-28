using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Widgets;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarPopupSurface
{
    private const float HandleWidth = 24;

    private const float ItemLabelWidth = 168;

    private const float ItemCellWidth = 56;

    private const float MoveButtonWidth = 28;

    private const float ItemEndWidth = 8;

    private const float RestoreWidth = 72;

    /// <summary>
    /// Every item of every layout, grouped and in the toolbar's order: one row per item with a checkbox for each layout that has it and
    /// buttons that move it within its group. Hiding an item in one layout leaves the others as they were.
    /// </summary>
    private void AddCustomizeRows( System.Collections.Generic.List<Widget> rows )
    {
        var toolbar = App.Toolbar;
        rows.Add( HelpRow( toolbar ) );
        rows.Add( CustomizeHeadRow( toolbar ) );
        foreach ( var group in ToolbarCatalog.EveryLayoutGroups( toolbar ) )
        {
            rows.Add( new SectionHeader( WidgetIds.WidgetIdsGroup + group.Id ) { Label = App.UiText.Popup.Groups[group.Id] } );
            for ( var index = 0; index < group.Names.Length; index++ )
            {
                rows.Add( CustomizeRow( toolbar, group.Names, index ) );
            }
        }
    }

    private Row HelpRow( ToolbarConfig toolbar )
    {
        var changed = IsAnyItemHidden( toolbar ) || !toolbar.ItemOrder.IsEmpty;

        return new Row( WidgetIds.CustomizeHelp, [
            new Caption( WidgetIds.CustomizeHint ) { Muted = true, Label = App.UiText.Popup.DragHint },
            new Button( WidgetIds.Restore, WidgetCommands.RestoreToolbar )
            {
                Look = WidgetLook.Link,
                Label = App.UiText.Popup.Restore,
                PreferredWidth = RestoreWidth,
                Enabled = changed,
                Hint = changed ? App.UiText.Popup.ShowEveryItemInBuiltInOrder : App.UiText.Popup.EveryItemShownInBuiltInOrder
            }
        ] )
        { Packed = true };
    }

    private static bool IsAnyItemHidden( ToolbarConfig toolbar ) =>
        ToolbarConfig.GridLayouts.Any( layout => toolbar.HiddenIn( layout )
            .Any( ToolbarCatalog.IsKnown ) );

    private Row CustomizeHeadRow( ToolbarConfig toolbar ) =>
        new Row( ToolbarGridNames.HeadRow, [
            new Spacer( ToolbarGridNames.HeadRow + WidgetIds.Indent ) { PreferredWidth = HandleWidth },
            new Caption( ToolbarGridNames.ShownIn ) { Muted = true, Label = App.UiText.Popup.ShownInLabel, PreferredWidth = ItemLabelWidth },
            .. ToolbarConfig.GridLayouts.Select( layout => ColumnHead( toolbar, layout, ItemCellWidth ) )
        ] )
        { Packed = true };

    private Row CustomizeRow( ToolbarConfig toolbar, ImmutableArray<string> names, int index )
    {
        var name = names[index];
        var id = App.Commands.Get( name ).Id.Value;

        var label = ItemLabel( name, toolbar );

        Button Move( string direction, string icon, bool possible ) =>
            new( direction + WidgetIds.Colon + id, direction + WidgetCommands.Colon + id )
            {
                Label = direction == TokenNames.Earlier ? App.UiText.Popup.MoveEarlier : App.UiText.Popup.MoveLater,
                IconKey = icon,
                PreferredWidth = MoveButtonWidth,
                Enabled = possible,
                Hint = App.UiText.Popup.MoveHint( label, direction == TokenNames.Earlier, possible )
            };

        return new Row( WidgetIds.Item + id, [
            new Handle( WidgetIds.Drag + id ) { PreferredWidth = HandleWidth, Hint = App.UiText.Popup.DragHint },
            ItemLabelButton( name, id, label, toolbar ),
            .. ToolbarConfig.GridLayouts.Select( layout => ItemCell( toolbar, name, id, layout ) ),
            Move( TokenNames.Earlier, ProtocolNames.MenuUp, index > 0 ),
            Move( "later", ProtocolNames.MenuDown, index < names.Length - 1 ),
            new Spacer( WidgetIds.End + id ) { PreferredWidth = ItemEndWidth }
        ] )
        { Packed = true, Grid = true };
    }

    private string ItemLabel( string name, ToolbarConfig toolbar ) => ToolbarItems.Label( App.Commands.Get( name ), toolbar, App.UiText );

    /// <summary>The item's icon and name, which switch it in every layout that has it.</summary>
    private Button ItemLabelButton( string name, string id, string label, ToolbarConfig toolbar )
    {
        var shown = toolbar.ShownEverywhere( id );

        return new Button( WidgetIds.Show + id, ToolbarGridNames.ItemRowCommand( id ) )
        {
            Look = WidgetLook.RowLabel,
            Label = label,
            IconKey = ToolbarItems.IsShapes( name, toolbar ) ? ProtocolNames.ToolsShapes : ToolbarItems.Icon( name ),
            PreferredWidth = ItemLabelWidth,
            Hint = App.UiText.Popup.ToggleEverywhere( label, shown )
        };
    }

    /// <summary>A checkbox where the layout has the item, a dash where it does not.</summary>
    private Widget ItemCell( ToolbarConfig toolbar, string name, string id, ToolbarLayout layout )
    {
        if ( !ToolbarCatalog.InLayout( layout, id ) )
        {
            return AbsentCell( toolbar, id, layout, ItemCellWidth );
        }

        var shown = toolbar.ShownIn( layout, id );
        var label = ItemLabel( name, toolbar with { Layout = layout } );

        return new Toggle( ToolbarGridNames.ItemCellPrefix + id + ':' + layout, ToolbarGridNames.ItemCellCommand( id, layout ), shown )
        {
            Look = WidgetLook.Check,
            Current = layout == toolbar.Layout,
            PreferredWidth = ItemCellWidth,
            Hint = App.UiText.Popup.LayoutItem( label, App.UiText.Popup.Layouts[layout], shown )
        };
    }
}
