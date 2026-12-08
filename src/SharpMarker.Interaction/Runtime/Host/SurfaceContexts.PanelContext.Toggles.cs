using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Presentation;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Palette and right-click menu rows name a toggle for what running it does next; Help keeps every command's stable label.</summary>
internal sealed partial class PanelContext
{
    /// <summary>A row's label: a toggle's label for its current state, otherwise the command's stable label.</summary>
    public string RowLabel( CommandDef command ) => command.Toggle is null ? command.Label : command.StateLabel( IsOn( command.Name ) );

    /// <summary>
    /// Whether a toggle is on now, so that running it turns it off. The toolbar and the status line count as on only while they show:
    /// while a mode hides the chrome, their commands leave the mode and show them.
    /// </summary>
    internal bool IsOn( string command ) => command switch
    {
        PaletteCommandNames.MultiMonitor => _owner.State.Config.Overlay.MultiMonitor,
        PaletteCommandNames.UseSeveralMonitors => _owner.State.Config.Overlay.UseSeveralMonitors,
        PaletteCommandNames.PagePerMonitor => _owner.State.Config.Overlay.PagePerMonitor,
        PaletteCommandNames.Motion => _owner.State.Config.Ui.MotionReduced,
        PaletteCommandNames.Landing => _owner.State.Config.Overlay.AnimatePalette,
        PaletteCommandNames.Notices => _owner.State.Config.Overlay.PaletteNoticeMs != PaletteNoticeLimits.Off,
        CommandNames.ToggleToolbar => ToolbarShowing,
        CommandNames.ToggleStatusBar => _owner.State.StatusBarShown,
        CommandNames.PausePresenterTimer => _owner.Timer.Running,
        CommandNames.ToggleZoomLock => ZoomLocked,
        CommandNames.PassthroughDrawToggle => Passthrough && Drawing != DrawRequest.Off,
        _ => IsChecked( command )
    };

    private bool ToolbarShowing => _owner.State is { ChromeHidden: false, Toolbar: { Visible: true, Display: not ToolbarDisplay.Hidden } } &&
                                   _owner.State.Config.Toolbar.Enabled;
}
