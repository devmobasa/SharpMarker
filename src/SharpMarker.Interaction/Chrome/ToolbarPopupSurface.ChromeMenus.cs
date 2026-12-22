using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Localization;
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
                rows.AddButton( ChromeMenuNames.HideBadge, App.UiText.Popup.Chrome.HideBadge, App.IsChecked( CommandNames.ToggleFloatingBadge ) );
                rows.AddButton( ChromeMenuNames.Settings + ChromeMenuNames.Badge, App.UiText.Popup.Chrome.BadgeSettings );

                break;
            case ChromeMenuNames.Timer:
                AddTimerRows( rows );

                break;
            case ChromeMenuNames.Hud:
                foreach ( var position in Enum.GetValues<InputHudPosition>( ) )
                {
                    rows.AddChoice( OverlayRowNames.PlacePrefix + position, App.UiText.Popup.HudPlace( position ),
                        position == App.InputHudPosition );
                }

                rows.AddButton( ChromeMenuNames.HideHud, App.UiText.Popup.Chrome.HideHud );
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
        rows.AddButton( ChromeMenuNames.TimerToggle, App.TimerRunning ? text.TimerPause : text.TimerStart );
        rows.AddButton( ChromeMenuNames.TimerReset, text.TimerReset );
        rows.Add( new Separator( TokenNames.Style ) );
        foreach ( var minutes in ChromeMenuNames.TimerLengths )
        {
            rows.AddChoice( ChromeMenuNames.TimerMinutes + minutes.ToString( CultureInfo.InvariantCulture ), text.TimerMinutes( minutes ),
                minutes == App.Config.Overlay.TimerMinutes );
        }

        rows.AddButton( ChromeMenuNames.TimerCustom, text.TimerCustom );
        rows.AddHeading( ChromeMenuNames.PositionHeading, App.UiText.Popup.HudPosition );
        AddCornerRows( rows, ChromeMenuNames.TimerPosition, App.StatusBarOptions.TimerPosition );
        rows.Add( new Separator( TokenNames.Settings ) );
        rows.AddButton( ChromeMenuNames.HideTimer, text.HideTimer );
        rows.AddButton( ChromeMenuNames.Settings + ChromeMenuNames.Timer, text.TimerSettings );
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
                Look = WidgetLook.Radio,
                Enabled = level <= Viewport.MaxZoom && (App.Viewport.Zoom == level || App.Availability( command ).Available)
            } );
        }

        rows.AddHeading( ChromeMenuNames.PositionHeading, App.UiText.Popup.HudPosition );
        AddCornerRows( rows, ChromeMenuNames.ZoomPosition, App.StatusBarOptions.ZoomPillPosition );
        rows.Add( new Separator( TokenNames.Settings ) );
        rows.AddToggle( ChromeMenuNames.OnlyZoomed, App.UiText.Popup.Chrome.OnlyZoomed, App.StatusBarOptions.ZoomPillOnlyWhenZoomed );
        rows.AddButton( ChromeMenuNames.HideZoom, App.UiText.Popup.Chrome.HideZoom );
        rows.AddButton( ChromeMenuNames.Settings + ChromeMenuNames.Zoom, App.UiText.Popup.Chrome.ZoomSettings );
    }

    private void AddCornerRows( List<Widget> rows, string prefix, BadgePosition current )
    {
        foreach ( var position in Enum.GetValues<BadgePosition>( ) )
        {
            rows.AddChoice( prefix + position, PositionLabel( position ), position == current );
        }
    }

    private void AddToolbarRows( List<Widget> rows )
    {
        var layouts = new List<Widget>( );
        AddCommands( layouts, CommandNames.ToolbarLayoutSimple, CommandNames.ToolbarLayoutRegular, CommandNames.ToolbarLayoutAdvanced );
        rows.AddHeading( ChromeMenuNames.LayoutHeading, App.UiText.Popup.Layout );
        rows.AddRange( layouts.Select( item => item with { Look = WidgetLook.Radio } ) );
        var text = App.UiText.Popup.Chrome;
        rows.AddHeading( ChromeMenuNames.DisplayHeading, text.Display );
        foreach ( var display in Enum.GetValues<ToolbarDisplay>( ) )
        {
            var label = display switch
            {
                ToolbarDisplay.Full => text.Full,
                ToolbarDisplay.Micro => text.Micro,
                _ => text.Hidden
            };

            rows.AddChoice( ChromeMenuNames.Display + display, label, App.Toolbar.Display == display );
        }

        rows.Add( new Separator( TokenNames.Style ) );
        rows.AddToggle( ChromeMenuNames.Icons, App.UiText.Popup.Icons, App.ShownToolbar.UseIcons );
        rows.AddToggle( ChromeMenuNames.Hints, App.UiText.Popup.Chrome.ShortcutHints, App.ShownToolbar.ShortcutHints );
        rows.Add( SharedToggle( TokenNames.Fade ) );
        rows.Add( SharedToggle( TokenNames.ShowAtStart ) );
        rows.Add( SharedToggle( TokenNames.Remember ) );
        rows.Add( new Separator( TokenNames.Settings ) );
        rows.Add( ToolbarSizeSlider( ) );
        rows.AddButton( ChromeMenuNames.DefaultSize, text.ResetSize, App.Toolbar.Scale != ToolbarScaleLimits.Default );
        AddHiddenItemsRow( rows );
        rows.AddButton( WidgetCommands.PaneCustomize, App.UiText.Popup.CustomizeItems );
        rows.AddButton( ChromeMenuNames.Settings + ChromeMenuNames.Toolbar, text.ToolbarSettings );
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
        rows.AddButton( ChromeMenuNames.HideItem + id, App.UiText.Popup.Chrome.HideItem, ToolbarCatalog.InLayout( App.Toolbar.Layout, id ) );
        rows.AddButton( ChromeMenuNames.Shortcut + command, App.UiText.Popup.Chrome.Shortcut );
        if ( ChromeMenuRows.HasToolOptions( command ) )
        {
            rows.AddButton( ChromeMenuNames.Options, App.UiText.Popup.Chrome.Options, App.Availability( command ).Available );
        }
    }

    private Outcome ActivateChrome( string command )
    {
        if ( command == ChromeMenuNames.Options )
        {
            var target = _pane[ChromeMenuNames.Item.Length..];
            App.Close( Id );
            var options = App.IsChecked( target ) ? Outcome.Consumed : App.ActivateToolbar( target );

            return options.Combine( App.OpenChromeMenu( TokenNames.Style, _anchor ) );
        }

        if ( ChromeMenuRows.Closes( command ) )
        {
            App.Close( Id );
        }

        var result = App.ChromeMenuAction( command );
        if ( !ChromeMenuRows.Closes( command ) )
        {
            Refresh( );
        }

        return result;
    }
}

/// <summary>The rows that the chrome's right-click menus are made of, and what a chosen row means for its menu.</summary>
internal static class ChromeMenuRows
{
    internal static void AddButton( this List<Widget> rows, string command, string label, bool enabled = true ) =>
        rows.Add( new Button( command, command ) { Label = label, Enabled = enabled } );

    internal static void AddToggle( this List<Widget> rows, string command, string label, bool current ) =>
        rows.Add( new Toggle( command, command, current ) { Label = label, Look = WidgetLook.Check } );

    /// <summary>One of several options of which exactly one holds, such as a corner.</summary>
    internal static void AddChoice( this List<Widget> rows, string command, string label, bool current ) =>
        rows.Add( new Toggle( command, command, current ) { Label = label, Look = WidgetLook.Radio } );

    /// <summary>Names the options below it, as "Position" does the corners.</summary>
    internal static void AddHeading( this List<Widget> rows, string id, string label ) => rows.Add( new SectionHeader( id ) { Label = label } );

    internal static bool Closes( string command ) => command is ChromeMenuNames.HideZoom or ChromeMenuNames.HideStatus or ChromeMenuNames.HideTimer or
        ChromeMenuNames.HideBadge or ChromeMenuNames.HideHud || command.StartsWith( ChromeMenuNames.HideItem, StringComparison.Ordinal ) ||
        command.StartsWith( ChromeMenuNames.Shortcut, StringComparison.Ordinal ) || command.StartsWith( ChromeMenuNames.Settings, StringComparison.Ordinal ) ||
        command == ChromeMenuNames.Display + ToolbarDisplay.Hidden || ChromeMenuNames.IsReplayChoice( command );

    /// <summary>The tools whose existing style pane has options; a context menu opens those same controls.</summary>
    internal static bool HasToolOptions( string command ) => command is CommandNames.EnterPenMode or CommandNames.ToggleShapePen or
        CommandNames.EnterHighlighterMode or CommandNames.EnterLineMode or CommandNames.EnterArrowMode or CommandNames.EnterRectangleMode or
        CommandNames.EnterEllipseMode or CommandNames.EnterPolygonMode or CommandNames.EnterRedactionMode or CommandNames.EnterTextMode or
        CommandNames.EnterStickyNoteMode or CommandNames.EnterCalloutMode or CommandNames.EnterObjectEraserMode or
        CommandNames.ToggleLaserPointer or CommandNames.ToggleSpotlight;
}
