using SharpMarker.Config;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Widgets;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarPopupSurface
{
    private string PaneTitle( string pane ) => PaneCaption( pane ).ToUpperInvariant( );

    private string PaneCaption( string pane ) => ChromeMenuNames.IsPane( pane ) ? ChromeTitle : pane switch
    {
        StampNames.Pane => App.UiText.Domain.Stamp,
        TokenNames.Overflow => App.UiText.Popup.Overflow,
        TokenNames.Style => App.UiText.Popup.Style,
        TokenNames.Layout => App.UiText.Popup.Layout,
        TokenNames.Shapes => App.UiText.Popup.Shapes,
        TokenNames.Customize => App.UiText.Popup.Customize,
        TokenNames.Presets => App.UiText.Popup.Presets,
        TokenNames.Palette => App.UiText.Popup.Palette,
        TokenNames.Tools => App.UiText.Popup.Tools,
        TokenNames.Canvas => App.UiText.Popup.Canvas,
        TokenNames.Session => App.UiText.Popup.Session,
        TokenNames.Settings => App.UiText.Popup.Settings,
        StatusBarNames.Pane => App.UiText.Popup.StatusBarHeading,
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
