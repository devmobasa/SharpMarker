using SharpMarker.Interaction.Localization;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarPopupSurface
{
    private (float Zoom, ToolbarConfig Toolbar, PresentationConfig Options, InputHudPosition Hud, BadgePosition Badge) _lastChrome;

    private (float, ToolbarConfig, PresentationConfig, InputHudPosition, BadgePosition) ChromeBasis =>
        (App.Viewport.Zoom, App.Toolbar, App.StatusBarOptions, App.InputHudPosition, App.Config.Overlay.FloatingBadgePosition);

    private string ChromeTitle( UiText text ) => _pane switch
    {
        ChromeMenuNames.Zoom => text.Popup.Chrome.Zoom,
        ChromeMenuNames.Toolbar => text.Popup.Chrome.Toolbar,
        ChromeMenuNames.Badge => text.Popup.Chrome.Badge,
        ChromeMenuNames.Hud => text.Popup.InputHUD,
        ChromeMenuNames.Timer => text.Popup.Chrome.Timer,
        _ when ChromeMenuNames.IsReplayPane( _pane ) => ReplayTitle( text ),
        _ => text.Commands.Entries[App.Commands.Get( _pane[ChromeMenuNames.Item.Length..] ).Id].Label
    };

    private void AddChromeRows( List<Widget> rows )
    {
        if ( ChromeMenuNames.IsReplayPane( _pane ) )
        {
            AddReplayRows( rows );

            return;
        }

        switch ( _pane )
        {
            case ChromeMenuNames.Zoom:
                AddZoomRows( rows );

                break;
            case ChromeMenuNames.Toolbar:
                AddToolbarRows( rows );

                break;
            case ChromeMenuNames.Badge:
                AddCornerRows( rows, ChromeMenuNames.BadgePosition, App.Config.Overlay.FloatingBadgePosition );
                AddChromeButton( rows, ChromeMenuNames.HideBadge, App.UiText.Popup.Chrome.HideBadge, App.IsChecked( CommandNames.ToggleFloatingBadge ) );
                AddChromeButton( rows, ChromeMenuNames.Settings + ChromeMenuNames.Badge, App.UiText.Popup.Chrome.BadgeSettings );

                break;
            case ChromeMenuNames.Timer:
                AddTimerRows( rows );

                break;
            case ChromeMenuNames.Hud:
                foreach ( var position in Enum.GetValues<InputHudPosition>( ) )
                {
                    AddChromeToggle( rows, OverlayRowNames.PlacePrefix + position, App.UiText.Popup.HudPlace( position ),
                        position == App.InputHudPosition );
                }

                AddChromeButton( rows, ChromeMenuNames.HideHud, App.UiText.Popup.Chrome.HideHud );
                AddCommands( rows, CommandNames.OpenInputHudSettings );

                break;
            default:
                AddItemRows( rows );

                break;
        }
    }

    private void AddTimerRows( List<Widget> rows )
    {
        var text = App.UiText.Popup.Chrome;
        AddChromeButton( rows, ChromeMenuNames.TimerToggle, App.TimerRunning ? text.TimerPause : text.TimerStart );
        AddChromeButton( rows, ChromeMenuNames.TimerReset, text.TimerReset );
        rows.Add( new Separator( TokenNames.Style ) );
        foreach ( var minutes in ChromeMenuNames.TimerLengths )
        {
            AddChromeToggle( rows, ChromeMenuNames.TimerMinutes + minutes.ToString( CultureInfo.InvariantCulture ), text.TimerMinutes( minutes ),
                minutes == App.Config.Overlay.TimerMinutes );
        }

        AddChromeButton( rows, ChromeMenuNames.TimerCustom, text.TimerCustom );
        rows.Add( new Separator( TokenNames.Layout ) );
        AddCornerRows( rows, ChromeMenuNames.TimerPosition, App.StatusBarOptions.TimerPosition );
        rows.Add( new Separator( TokenNames.Settings ) );
        AddChromeButton( rows, ChromeMenuNames.HideTimer, text.HideTimer );
        AddChromeButton( rows, ChromeMenuNames.Settings + ChromeMenuNames.Timer, text.TimerSettings );
    }

    private void AddZoomRows( List<Widget> rows )
    {
        foreach ( var level in ChromeMenuNames.ZoomLevels )
        {
            var command = level > App.Viewport.Zoom ? CommandNames.ZoomIn : CommandNames.ZoomOut;
            if ( level == 1 )
            {
                command = CommandNames.ResetZoom;
            }

            rows.Add( new Toggle( ChromeMenuNames.ZoomLevel + level.ToString( CultureInfo.InvariantCulture ),
                ChromeMenuNames.ZoomLevel + level.ToString( CultureInfo.InvariantCulture ), App.Viewport.Zoom == level )
            {
                Label = App.UiText.Zoom.Percentage( level, false ),
                Look = WidgetLook.Check,
                Enabled = level <= Viewport.MaxZoom && (App.Viewport.Zoom == level || App.Availability( command ).Available)
            } );
        }

        rows.Add( new Separator( TokenNames.Layout ) );
        AddCornerRows( rows, ChromeMenuNames.ZoomPosition, App.StatusBarOptions.ZoomPillPosition );
        rows.Add( new Separator( TokenNames.Settings ) );
        AddChromeToggle( rows, ChromeMenuNames.OnlyZoomed, App.UiText.Popup.Chrome.OnlyZoomed, App.StatusBarOptions.ZoomPillOnlyWhenZoomed );
        AddChromeButton( rows, ChromeMenuNames.HideZoom, App.UiText.Popup.Chrome.HideZoom );
        AddChromeButton( rows, ChromeMenuNames.Settings + ChromeMenuNames.Zoom, App.UiText.Popup.Chrome.ZoomSettings );
    }

    private void AddCornerRows( List<Widget> rows, string prefix, BadgePosition current )
    {
        foreach ( var position in Enum.GetValues<BadgePosition>( ) )
        {
            AddChromeToggle( rows, prefix + position, PositionLabel( position ), position == current );
        }
    }

    private void AddToolbarRows( List<Widget> rows )
    {
        var layouts = new List<Widget>( );
        AddCommands( layouts, CommandNames.ToolbarLayoutSimple, CommandNames.ToolbarLayoutRegular, CommandNames.ToolbarLayoutAdvanced );
        rows.AddRange( layouts.Select( item => item with { Look = WidgetLook.Check } ) );
        rows.Add( new Separator( TokenNames.Layout ) );
        var text = App.UiText.Popup.Chrome;
        foreach ( var display in Enum.GetValues<ToolbarDisplay>( ) )
        {
            var label = display switch
            {
                ToolbarDisplay.Full => text.Full,
                ToolbarDisplay.Micro => text.Micro,
                _ => text.Hidden
            };

            AddChromeToggle( rows, ChromeMenuNames.Display + display, label, App.Toolbar.Display == display );
        }

        rows.Add( new Separator( TokenNames.Style ) );
        AddChromeToggle( rows, ChromeMenuNames.Icons, App.UiText.Popup.Icons, App.ShownToolbar.UseIcons );
        AddChromeToggle( rows, ChromeMenuNames.Hints, App.UiText.Popup.Chrome.ShortcutHints, App.ShownToolbar.ShortcutHints );
        rows.Add( SharedToggle( TokenNames.Fade ) );
        rows.Add( SharedToggle( TokenNames.ShowAtStart ) );
        rows.Add( SharedToggle( TokenNames.Remember ) );
        rows.Add( new Separator( TokenNames.Settings ) );
        rows.Add( ToolbarSizeSlider( ) );
        AddChromeButton( rows, ChromeMenuNames.DefaultSize, text.ResetSize, App.Toolbar.Scale != ToolbarScaleLimits.Default );
        AddHiddenItemsRow( rows );
        AddChromeButton( rows, WidgetCommands.PaneCustomize, App.UiText.Popup.CustomizeItems );
        AddChromeButton( rows, ChromeMenuNames.Settings + ChromeMenuNames.Toolbar, text.ToolbarSettings );
    }

    /// <summary>Says how many of this layout's buttons are hidden, which the toolbar itself cannot, and leads to where they come back.</summary>
    private void AddHiddenItemsRow( List<Widget> rows )
    {
        var count = HiddenItemCount( );
        if ( count > 0 )
        {
            rows.Add( new Button( WidgetIds.HiddenItems, WidgetCommands.PaneCustomize ) { Label = App.UiText.Popup.HiddenItems( count ) } );
        }
    }

    private int HiddenItemCount( )
    {
        var toolbar = App.Toolbar;

        return ToolbarCatalog
            .EveryLayoutGroups( toolbar )
            .SelectMany( group => group.Names )
            .Select( ToolbarCatalog.IdOf )
            .Count( id => ToolbarCatalog.InLayout( toolbar.Layout, id ) && !toolbar.ShownIn( toolbar.Layout, id ) );
    }

    private void AddItemRows( List<Widget> rows )
    {
        var command = _pane[ChromeMenuNames.Item.Length..];
        var id = App.Commands.Get( command ).Id.Value;
        AddChromeButton( rows, ChromeMenuNames.HideItem + id, App.UiText.Popup.Chrome.HideItem, ToolbarCatalog.InLayout( App.Toolbar.Layout, id ) );
        AddChromeButton( rows, ChromeMenuNames.Shortcut + command, App.UiText.Popup.Chrome.Shortcut );
        if ( HasToolOptions( command ) )
        {
            AddChromeButton( rows, ChromeMenuNames.Options, App.UiText.Popup.Chrome.Options, App.Availability( command ).Available );
        }
    }

    private static void AddChromeButton( List<Widget> rows, string command, string label, bool enabled = true ) =>
        rows.Add( new Button( command, command ) { Label = label, Enabled = enabled } );

    private static void AddChromeToggle( List<Widget> rows, string command, string label, bool current ) =>
        rows.Add( new Toggle( command, command, current ) { Label = label, Look = WidgetLook.Check } );

    private Outcome ActivateChrome( string command )
    {
        if ( command == ChromeMenuNames.Options )
        {
            var target = _pane[ChromeMenuNames.Item.Length..];
            App.Close( Id );
            var options = App.IsChecked( target ) ? Outcome.Consumed : App.ActivateToolbar( target );

            return options.Combine( App.OpenChromeMenu( TokenNames.Style, _anchor ) );
        }

        if ( ClosesChromeMenu( command ) )
        {
            App.Close( Id );
        }

        var result = App.ChromeMenuAction( command );
        if ( !ClosesChromeMenu( command ) )
        {
            Refresh( );
        }

        return result;
    }

    private static bool ClosesChromeMenu( string command ) => command is ChromeMenuNames.HideZoom or ChromeMenuNames.HideStatus or ChromeMenuNames.HideTimer or
        ChromeMenuNames.HideBadge or ChromeMenuNames.HideHud || command.StartsWith( ChromeMenuNames.HideItem, StringComparison.Ordinal ) ||
        command.StartsWith( ChromeMenuNames.Shortcut, StringComparison.Ordinal ) || command.StartsWith( ChromeMenuNames.Settings, StringComparison.Ordinal ) ||
        command == ChromeMenuNames.Display + ToolbarDisplay.Hidden || ChromeMenuNames.IsReplayChoice( command );

    /// <summary>The tools whose existing style pane has options; a context menu opens those same controls.</summary>
    private static bool HasToolOptions( string command ) => command is CommandNames.EnterPenMode or CommandNames.ToggleShapePen or
        CommandNames.EnterHighlighterMode or CommandNames.EnterLineMode or CommandNames.EnterArrowMode or CommandNames.EnterRectangleMode or
        CommandNames.EnterEllipseMode or CommandNames.EnterPolygonMode or CommandNames.EnterRedactionMode or CommandNames.EnterTextMode or
        CommandNames.EnterStickyNoteMode or CommandNames.EnterCalloutMode or CommandNames.EnterObjectEraserMode or
        CommandNames.ToggleLaserPointer or CommandNames.ToggleSpotlight;
}
