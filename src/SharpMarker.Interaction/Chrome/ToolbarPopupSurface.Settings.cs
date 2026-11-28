using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Widgets;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarPopupSurface
{
    private const float SettingLabelWidth = 120;

    private const float SettingCellWidth = 64;

    private const float SettingsPaneWidth = 320;

    private const float CustomizePaneWidth = 424;

    private const float DefaultPaneWidth = 280;

    private const string OverlayHeader = "overlay-preferences";

    /// <summary>The width of a row's "…" settings button, which sits centred over the grids' last column.</summary>
    private const float MoreWidth = 32;

    /// <summary>The input HUD grid's columns, left to right, and their headings.</summary>
    private static readonly (string Name, Func<PopupText, string> Label)[] HudColumns =
    [
        (nameof( PopupText.Left ), text => text.Left), (nameof( PopupText.Center ), text => text.Center), (nameof( PopupText.Right ), text => text.Right)
    ];

    private static readonly string[] SharedOptions = [TokenNames.Pin, TokenNames.Fade, TokenNames.Remember];

    /// <summary>
    /// The layout and position commands, overlay switches, toolbar preferences, per-layout grid and Customize.
    /// </summary>
    private void AddSettingsRows( System.Collections.Generic.List<Widget> rows )
    {
        AddCommands( rows, CommandNames.ToolbarLayoutSimple, CommandNames.ToolbarLayoutRegular, CommandNames.ToolbarLayoutAdvanced,
            CommandNames.ResetToolbarPosition, CommandNames.OpenConfigurator );

        AddOverlaySettingsRows( rows );

        rows.Add( new SectionHeader( ToolbarGridNames.PreferencesHeader ) { Label = App.UiText.Popup.PreferencesTitle } );
        foreach ( var option in SharedOptions )
        {
            rows.Add( SharedToggle( option ) );
        }

        rows.Add( new Toggle( PresetNoticeNames.Widget, PresetNoticeNames.Command, App.PresetToasts )
        {
            Look = WidgetLook.Check,
            Label = App.UiText.Popup.PresetNotices
        } );

        rows.Add( SettingsHeadRow( App.Toolbar ) );
        foreach ( var (token, label) in App.UiText.Popup.LayoutSections )
        {
            rows.Add( SettingRow( App.Toolbar, token, label ) );
        }

        rows.Add( new Button( WidgetIds.Customize, WidgetCommands.PaneCustomize ) { Label = App.UiText.Popup.CustomizeItems } );
        rows.Add( new Button( StatusBarNames.Pane, WidgetCommands.Pane + StatusBarNames.Pane ) { Label = App.UiText.Popup.StatusBar } );
    }

    private void AddOverlaySettingsRows( System.Collections.Generic.List<Widget> rows )
    {
        rows.Add( new SectionHeader( OverlayHeader ) { Label = App.UiText.Popup.OVERLAY } );
        rows.Add( FeatureRow( OverlayRowNames.InputHudRow, CommandIds.PresentToggleInputHud, CommandNames.ToggleInputHud, App.UiText.Popup.InputHUD,
            OverlayRowNames.InputHudMore, CommandNames.OpenInputHudSettings, App.UiText.Popup.InputHudSettings ) );

        AddHudPlaceRows( rows );
        rows.Add( FeatureRow( OverlayRowNames.ClickHighlightsRow, CommandIds.PresentToggleClickHighlights, CommandNames.ToggleClickHighlights,
            App.UiText.Popup.ClickHighlights, OverlayRowNames.ClickHighlightsMore, CommandNames.OpenClickHighlightSettings,
            App.UiText.Popup.ClickHighlightSettings ) );
    }

    /// <summary>
    /// An overlay feature's switch, then a "…" button that opens the feature's section of the Settings window, centred over the last column of
    /// the grids so it clears the scroll bar.
    /// </summary>
    private Row FeatureRow( string id, string toggleId, string command, string label, string moreId, string moreCommand, string moreLabel ) =>
        new Row( id, [
            new Toggle( toggleId, command, App.IsChecked( command ) ) { Look = WidgetLook.Check, Label = label },
            new Button( moreId, moreCommand ) { Look = WidgetLook.Pill, Label = OverlayRowNames.More, Hint = moreLabel, PreferredWidth = MoreWidth },
            new Spacer( moreId + WidgetIds.Indent ) { PreferredWidth = (SettingCellWidth - MoreWidth) / 2 }
        ] )
        { Packed = true };

    /// <summary>
    /// The input HUD's six places as a grid under its row, laid out like the layouts grid below: columns Left, Center and Right, rows Top and
    /// Bottom. The place in use is ticked; a click moves the chips there and keeps the pane open.
    /// </summary>
    private void AddHudPlaceRows( System.Collections.Generic.List<Widget> rows )
    {
        rows.Add( new Row( OverlayRowNames.PlaceHead, [
            new Caption( OverlayRowNames.PlaceCaption ) { Muted = true, Label = App.UiText.Popup.HudPosition, PreferredWidth = SettingLabelWidth },
            .. HudColumns.Select( column => new Caption( OverlayRowNames.PlaceColumnPrefix + column.Name )
            {
                Label = column.Label( App.UiText.Popup ),
                Centered = true,
                PreferredWidth = SettingCellWidth
            } )
        ] )
        { Packed = true } );

        rows.Add( HudPlaceRow( App.UiText.Popup.Top, InputHudPosition.TopLeft, InputHudPosition.TopCenter, InputHudPosition.TopRight ) );
        rows.Add( HudPlaceRow( App.UiText.Popup.Bottom, InputHudPosition.BottomLeft, InputHudPosition.BottomCenter, InputHudPosition.BottomRight ) );
    }

    private Row HudPlaceRow( string label, params InputHudPosition[] places ) =>
        new Row( OverlayRowNames.PlaceRowPrefix + places[0], [
            new Caption( OverlayRowNames.PlaceLabelPrefix + places[0] ) { Label = label, PreferredWidth = SettingLabelWidth },
            .. places.Select( place => new Toggle( OverlayRowNames.PlacePrefix + place, OverlayRowNames.PlacePrefix + place,
                place == App.InputHudPosition )
            {
                Look = WidgetLook.Check,
                PreferredWidth = SettingCellWidth,
                Hint = App.UiText.Popup.HudPlace( place )
            } )
        ] )
        { Packed = true, Grid = true };

    private Toggle SharedToggle( string option )
    {
        var toolbar = App.Toolbar;

        return new Toggle( option, WidgetCommands.Pref + option, option switch
        {
            TokenNames.Pin => toolbar.Pinned,
            TokenNames.ShowAtStart => toolbar.ShowAtStart,
            TokenNames.Fade => toolbar.IdleFade,
            _ => toolbar.RememberState
        } )
        {
            Look = WidgetLook.Check,
            Label = option switch
            {
                TokenNames.Pin => App.UiText.Popup.PinToolbar,
                TokenNames.ShowAtStart => App.UiText.Popup.ShowAtStart,
                TokenNames.Fade => App.UiText.Popup.DimWhenIdle,
                TokenNames.Remember => App.UiText.Popup.RememberToolbar,
                _ => option
            }
        };
    }

    private float PaneWidth( ) => _pane switch
    {
        TokenNames.Settings => SettingsPaneWidth,
        TokenNames.Customize => CustomizePaneWidth,
        _ => DefaultPaneWidth
    };

    private Row SettingsHeadRow( ToolbarConfig toolbar ) =>
        new Row( ToolbarGridNames.HeadRow, [
            new Caption( ToolbarGridNames.ShownIn ) { Muted = true, Label = App.UiText.Popup.ShownInLabel, PreferredWidth = SettingLabelWidth },
            .. ToolbarConfig.GridLayouts.Select( layout => ColumnHead( toolbar, layout, SettingCellWidth ) )
        ] )
        { Packed = true };

    /// <summary>One setting: its label, which switches it in every layout at once, and one checkbox per layout.</summary>
    private Row SettingRow( ToolbarConfig toolbar, string token, string label )
    {
        var setting = ToolbarCommands.SettingOf( token )!.Value;
        var everywhere = toolbar.OnEverywhere( setting );

        return new Row( ToolbarGridNames.SettingRowPrefix + token, [
            new Button( ToolbarGridNames.SettingLabelPrefix + token, ToolbarGridNames.RowCommand( token ) )
            {
                Look = WidgetLook.RowLabel,
                Label = label,
                PreferredWidth = SettingLabelWidth,
                Hint = App.UiText.Popup.ToggleSetting( label, everywhere )
            },
            .. ToolbarConfig.GridLayouts.Select( layout => SettingCell( toolbar, token, label, layout ) )
        ] )
        { Packed = true, Grid = true };
    }

    private Toggle SettingCell( ToolbarConfig toolbar, string token, string label, ToolbarLayout layout )
    {
        var on = toolbar.ValueIn( layout, ToolbarCommands.SettingOf( token )!.Value );

        return new Toggle( ToolbarGridNames.SettingCellPrefix + token + ':' + layout, ToolbarGridNames.CellCommand( token, layout ), on )
        {
            Look = WidgetLook.Check,
            Current = layout == toolbar.Layout,
            PreferredWidth = SettingCellWidth,
            Hint = App.UiText.Popup.LayoutSetting( label, App.UiText.Popup.Layouts[layout], on )
        };
    }
}
