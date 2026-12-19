using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Widgets;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarPopupSurface
{
    private string PaneTitle( string pane ) => PaneCaption( pane, App.UiText );

    private string PaneCaption( string pane, UiText text ) => ChromeMenuNames.IsPane( pane ) ? ChromeTitle( text ) : pane switch
    {
        StampNames.Pane => text.Domain.Stamp,
        TokenNames.Overflow => text.Popup.Overflow,
        TokenNames.Style => text.Popup.Style,
        TokenNames.Layout => text.Popup.Layout,
        TokenNames.Shapes => text.Popup.Shapes,
        TokenNames.Customize => text.Popup.Customize,
        TokenNames.Presets => text.Popup.Presets,
        TokenNames.Palette => text.Popup.Palette,
        TokenNames.Tools => text.Popup.Tools,
        TokenNames.Canvas => text.Popup.Canvas,
        TokenNames.Session => text.Popup.Session,
        TokenNames.Settings => text.Popup.Settings,
        StatusBarNames.Pane => text.Popup.StatusBarHeading,
        TokenNames.Background => text.Properties.Background,
        _ => pane
    };

    private void AddStatusBarRows( List<Widget> rows )
    {
        foreach ( var item in StatusBarNames.Items )
        {
            rows.Add( new Toggle( item.Key, StatusBarNames.ItemPrefix + item.Id, item.Read( App.StatusBarOptions ) )
            {
                Label = App.UiText.Popup.StatusItems[item.Item],
                Look = WidgetLook.Check
            } );
        }

        rows.Add( new Toggle( StatusBarNames.InteractiveKey, StatusBarNames.InteractiveCommand, App.StatusBarOptions.StatusBarInteractive )
        {
            Label = App.UiText.Popup.Interactive,
            Hint = App.UiText.Popup.ClicksPassThroughWhenOff,
            Look = WidgetLook.Check
        } );

        foreach ( var position in Enum.GetValues<BadgePosition>( ) )
        {
            rows.Add( new Toggle( StatusBarNames.PositionPrefix + position, StatusBarNames.PositionPrefix + position,
                position == App.StatusBarOptions.StatusBarPosition )
            { Label = PositionLabel( position ), Look = WidgetLook.Check } );
        }

        AddChromeButton( rows, ChromeMenuNames.HideStatus, App.UiText.Popup.Chrome.HideStatus );
        AddChromeButton( rows, ChromeMenuNames.Settings + StatusBarNames.Pane, App.UiText.Popup.Chrome.StatusSettings );
    }

    private string PositionLabel( BadgePosition position ) => position switch
    {
        BadgePosition.TopLeft => App.UiText.Popup.TopLeft,
        BadgePosition.TopRight => App.UiText.Popup.TopRight,
        BadgePosition.BottomLeft => App.UiText.Popup.BottomLeft,
        _ => App.UiText.Popup.BottomRight
    };
}
