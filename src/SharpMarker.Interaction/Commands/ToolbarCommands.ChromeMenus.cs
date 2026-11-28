using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ToolbarCommands
{
    /// <summary>Hides the button in this layout and offers it back at once, as nothing left on the toolbar says it went.</summary>
    private Outcome HideItem( string id )
    {
        var layout = State.Toolbar.Layout;
        var command = Commands.All.First( item => item.Id.Value == id );
        var hidden = _owner.UiText.ToolbarNotices.ItemHidden( ToolbarItems.Label( command, State.Toolbar, _owner.UiText ) );
        var undo = new NoticeAction( ChromeMenuNames.UndoHide, _owner.UiText.Feedback.Undo,
            ( ) => ConfigureToolbar( State.Toolbar.WithItemShownIn( layout, id, true ) ) );

        var outcome = ConfigureToolbar( State.Toolbar.WithItemShownIn( layout, id, false ) );
        _owner.Offer( ChromeMenuNames.HiddenToast, hidden, undo, stands: ( ) => !State.Toolbar.ShownIn( layout, id ) );

        return outcome;
    }

    internal Outcome ChromeMenuAction( string command )
    {
        if ( command.StartsWith( ChromeMenuNames.Settings, StringComparison.Ordinal ) )
        {
            return OpenChromeSettings( command[ChromeMenuNames.Settings.Length..] );
        }

        if ( command.StartsWith( ChromeMenuNames.Shortcut, StringComparison.Ordinal ) )
        {
            return _owner.Chrome.EditShortcut( Commands.Get( command[ChromeMenuNames.Shortcut.Length..] ) );
        }

        if ( command.StartsWith( ChromeMenuNames.HideItem, StringComparison.Ordinal ) )
        {
            return HideItem( command[ChromeMenuNames.HideItem.Length..] );
        }

        if ( command.StartsWith( ChromeMenuNames.ZoomLevel, StringComparison.Ordinal ) &&
             float.TryParse( command.AsSpan( ChromeMenuNames.ZoomLevel.Length ), CultureInfo.InvariantCulture, out var level ) &&
             ChromeMenuNames.ZoomLevels.Contains( level ) )
        {
            return _owner.Scenes.ZoomTo( level, new( State.Viewport.Size.Width / 2, State.Viewport.Size.Height / 2 ) );
        }

        if ( command.StartsWith( ChromeMenuNames.ZoomPosition, StringComparison.Ordinal ) &&
             Enum.TryParse<BadgePosition>( command[ChromeMenuNames.ZoomPosition.Length..], out var zoomPosition ) )
        {
            return _owner.PaletteCommands.Run( PaletteCommandNames.ZoomPosition, zoomPosition ) ?? Outcome.Consumed;
        }

        if ( command.StartsWith( ChromeMenuNames.BadgePosition, StringComparison.Ordinal ) &&
             Enum.TryParse<BadgePosition>( command[ChromeMenuNames.BadgePosition.Length..], out var badgePosition ) )
        {
            State.Config = State.Config with { Overlay = State.Config.Overlay with { FloatingBadgePosition = badgePosition } };

            return Outcome.With( new SaveConfiguration( State.Config ) );
        }

        if ( command == ChromeMenuNames.OnlyZoomed )
        {
            var only = !State.StatusBarOptions.ZoomPillOnlyWhenZoomed;
            State.StatusBarOptions = State.StatusBarOptions with { ZoomPillOnlyWhenZoomed = only };

            return _owner.RememberOverlay( OverlayPreference.ZoomOnlyWhenZoomed, only );
        }

        return HideChrome( command ) ?? TimerMenuAction( command ) ?? ReplayMenuAction( command ) ?? ConfigureChromeToolbar( command );
    }

    private Outcome OpenChromeSettings( string pane )
    {
        var field = pane switch
        {
            ChromeMenuNames.Zoom => new ConfiguratorFieldTarget( ConfiguratorSections.Overlay, ZoomPillNames.ShowKey ),
            ChromeMenuNames.Timer => new( ConfiguratorSections.Overlay, LocalNames.TimerMinutes ),
            ChromeMenuNames.ReplayMore => new( LocalNames.Drawing, LocalNames.ReplayHoldLast ),
            StatusBarNames.Pane => new( ConfiguratorSections.Overlay, LocalNames.ShowStatus ),
            ChromeMenuNames.Badge => new( ConfiguratorSections.Overlay, LocalNames.ShowBadge ),
            _ => new( LocalNames.Toolbar, TokenNames.Layout )
        };

        return _owner.PaletteCommands.ShowSetting( field );
    }

    private Outcome? HideChrome( string action )
    {
        var text = _owner.UiText.Popup.Chrome;
        var target = action switch
        {
            ChromeMenuNames.HideZoom => (CommandNames.ToggleZoomChip, text.RestoreZoom),
            ChromeMenuNames.HideStatus => (CommandNames.ToggleStatusBar, text.RestoreStatus),
            ChromeMenuNames.HideBadge => (CommandNames.ToggleFloatingBadge, text.RestoreBadge),
            ChromeMenuNames.HideHud => (CommandNames.ToggleInputHud, text.RestoreHud),
            ChromeMenuNames.HideTimer => (CommandNames.TogglePresenterTimer, text.RestoreTimer),
            _ => ( (string Command, string Notice)? ) null
        };
        if ( target is not { } hide )
        {
            return null;
        }

        var result = _owner.Execute( hide.Command );
        _owner.Results.HiddenChrome( hide.Command, hide.Notice );

        return result;
    }

    private Outcome? TimerMenuAction( string command )
    {
        if ( command.StartsWith( ChromeMenuNames.TimerMinutes, StringComparison.Ordinal ) &&
             int.TryParse( command.AsSpan( ChromeMenuNames.TimerMinutes.Length ), CultureInfo.InvariantCulture, out var minutes ) )
        {
            return _owner.Chrome.SetTimerMinutes( minutes );
        }

        if ( command.StartsWith( ChromeMenuNames.TimerPosition, StringComparison.Ordinal ) &&
             Enum.TryParse<BadgePosition>( command[ChromeMenuNames.TimerPosition.Length..], out var position ) )
        {
            return _owner.Chrome.PlaceTimer( position );
        }

        return command switch
        {
            ChromeMenuNames.TimerToggle => _owner.Execute( CommandNames.PausePresenterTimer ),
            ChromeMenuNames.TimerReset => _owner.Execute( CommandNames.ResetPresenterTimer ),
            ChromeMenuNames.TimerCustom => _owner.Chrome.PromptTimerMinutes( ),
            _ => null
        };
    }

    private Outcome ConfigureChromeToolbar( string command )
    {
        var toolbar = State.Toolbar;
        if ( command.StartsWith( ChromeMenuNames.Display, StringComparison.Ordinal ) &&
             Enum.TryParse<ToolbarDisplay>( command[ChromeMenuNames.Display.Length..], out var display ) )
        {
            return ConfigureToolbar( toolbar with { Display = display } );
        }

        if ( command == ChromeMenuNames.Icons )
        {
            return ConfigureToolbar( toolbar.WithValueIn( toolbar.Layout, ToolbarLayoutSetting.UseIcons, !toolbar.ForCurrentLayout( ).UseIcons ) );
        }

        if ( command == ChromeMenuNames.Hints )
        {
            return ConfigureToolbar( toolbar.WithValueIn( toolbar.Layout, ToolbarLayoutSetting.ShortcutHints, !toolbar.ForCurrentLayout( ).ShortcutHints ) );
        }

        var scale = command == ChromeMenuNames.DefaultSize ? ToolbarScaleLimits.Default : toolbar.Scale;

        return ConfigureToolbar( toolbar with { Scale = scale } );
    }
}

file static class LocalNames
{
    internal const string Toolbar = "toolbar";

    internal const string ShowStatus = "showStatusBar";

    internal const string ShowBadge = "showFloatingBadge";

    internal const string TimerMinutes = "timerMinutes";

    internal const string Drawing = "drawing";

    internal const string ReplayHoldLast = "replayHoldLastSeconds";
}
