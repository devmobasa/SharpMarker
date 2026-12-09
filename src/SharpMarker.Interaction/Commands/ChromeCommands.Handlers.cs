using SharpMarker.Config;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ChromeCommands
{
    /// <summary>A recording command, run by the recording's lifecycle; declared before the table that reads it, as static fields start in order.</summary>
    private static readonly Func<ChromeCommands, CommandCall, Outcome> Recorded =
        static ( chrome, call ) => chrome._owner.Recording.Command( call.Name ) ?? Outcome.Consumed;

    /// <summary>
    /// The toolbar commands by id. Toggling, cycling and focusing the toolbar leave a chrome mode that hides it first; the layouts and the
    /// reset change it; every one keeps the text being typed and saves the toolbar.
    /// </summary>
    internal static CommandTable<ChromeCommands> ToolbarHandlers { get; } = new(
    [
        (CommandNames.ToggleToolbar, static ( chrome, call ) => chrome.ChromeCommandInMode( call.Name ) ?? chrome.ToggleToolbar( )),
        (CommandNames.CycleToolbarDisplay, static ( chrome, call ) => chrome.ChromeCommandInMode( call.Name ) ?? chrome.CycleToolbarDisplay( )),
        (CommandNames.FocusToolbar, static ( chrome, call ) => chrome.ChromeCommandInMode( call.Name ) ?? chrome.FocusToolbar( )),
        (CommandNames.ToolbarLayoutSimple, static ( chrome, _ ) => chrome.ChooseLayout( ToolbarLayout.Simple )),
        (CommandNames.ToolbarLayoutRegular, static ( chrome, _ ) => chrome.ChooseLayout( ToolbarLayout.Regular )),
        (CommandNames.ToolbarLayoutAdvanced, static ( chrome, _ ) => chrome.ChooseLayout( ToolbarLayout.Advanced )),
        (CommandNames.ResetToolbarPosition, static ( chrome, _ ) => chrome.ResetToolbarPosition( ))
    ] );

    /// <summary>A toolbar command that no row takes leaves the toolbar as it is and saves it, as the switch before did.</summary>
    internal Outcome ToolbarCommand( CommandCall call ) => ToolbarHandlers.Run( this, call ) ?? SaveToolbarState( );

    /// <summary>The presentation commands by id: recording, the pointer modes, the badges and chips, the timer, Help, the chrome modes and colours.</summary>
    internal static CommandTable<ChromeCommands> PresentationHandlers { get; } = new(
    [
        // recording
        (CommandNames.RecordScreen, Recorded),
        (CommandNames.RecoverRecording, Recorded),
        (CommandNames.DiscardRecording, Recorded),
        (CommandNames.ShowWaitingMessages, static ( chrome, _ ) => chrome._owner.Decisions.Show( )),
        (CommandNames.ShowLastNotice, static ( chrome, _ ) => chrome._owner.Results.Reopen( )),

        // pointer
        (CommandNames.ToggleLaserPointer, static ( chrome, _ ) => chrome.TogglePointer( PresentationMode.Laser )),
        (CommandNames.ToggleSpotlight, static ( chrome, _ ) => chrome.TogglePointer( PresentationMode.Spotlight )),
        (CommandNames.ToggleHighlightPointer, static ( chrome, _ ) => chrome.TogglePointer( PresentationMode.Highlight )),
        (CommandNames.IncreaseSpotlightMagnification, static ( chrome, _ ) => chrome.AdjustSpotlight( 1 )),
        (CommandNames.DecreaseSpotlightMagnification, static ( chrome, _ ) => chrome.AdjustSpotlight( -1 )),
        (CommandNames.ToggleClickHighlights, static ( chrome, _ ) => chrome.ToggleClicks( )),

        // chrome
        (CommandNames.ToggleStatusBar, static ( chrome, call ) => chrome.ChromeCommandInMode( call.Name ) ?? chrome.ToggleStatusBar( )),
        (CommandNames.ToggleFloatingBadge, static ( chrome, _ ) => chrome.ToggleFloatingBadge( )),
        (CommandNames.ToggleZoomChip, static ( chrome, _ ) => chrome.ToggleZoomPill( )),
        (CommandNames.TogglePresenterTimer, static ( chrome, _ ) => chrome.TogglePresenterTimer( )),
        (CommandNames.PausePresenterTimer, static ( chrome, _ ) => chrome.PausePresenterTimer( )),
        (CommandNames.ResetPresenterTimer, static ( chrome, _ ) => chrome.ResetPresenterTimer( )),
        (CommandNames.ToggleHelp, static ( chrome, _ ) => chrome.ToggleHelp( false )),
        (CommandNames.ToggleQuickHelp, static ( chrome, _ ) => chrome.ToggleHelp( true )),
        (CommandNames.TogglePresenterMode, static ( chrome, _ ) => chrome._owner.Presenter.Toggle( )),
        (CommandNames.ToggleFocusMode, static ( chrome, _ ) => chrome.ToggleFocus( )),
        (CommandNames.TogglePassthrough, static ( chrome, _ ) => chrome._owner.Passthrough.TogglePassthrough( )),
        (CommandNames.PassthroughDrawToggle, static ( chrome, call ) => chrome._owner.Passthrough.ToggleDrawing( call.Value is DrawRequest.Held )),
        (CommandNames.PassthroughDrawStroke, static ( chrome, _ ) => chrome._owner.Passthrough.ArmStroke( )),
        (CommandNames.ToggleInputHud, static ( chrome, _ ) => chrome.ToggleInputHud( )),
        (CommandNames.CycleInputHudPosition, static ( chrome, _ ) => chrome.PlaceInputHud( NextHudPlace( chrome.State.InputHudOptions.Position ), true )),

        // colours
        (CommandNames.ColorProfileNormal, static ( chrome, _ ) => chrome.ChooseColors( ColorProfile.Normal )),
        (CommandNames.ColorProfilePrint, static ( chrome, _ ) => chrome.ChooseColors( ColorProfile.Print )),
        (CommandNames.ColorProfileHighContrast, static ( chrome, _ ) => chrome.ChooseColors( ColorProfile.HighContrast )),
        (CommandNames.RenderProfileNext, static ( chrome, _ ) => chrome.CycleProfile( 1 )),
        (CommandNames.RenderProfilePrevious, static ( chrome, _ ) => chrome.CycleProfile( -1 )),
        (CommandNames.RenderProfileOff, static ( chrome, _ ) => chrome.ChooseColors( ColorProfile.Normal )),
        (CommandNames.ToggleStrokeHalo, static ( chrome, _ ) => chrome.ToggleStrokeHalo( )),
        (CommandNames.ToggleSmartGuides, static ( chrome, _ ) => chrome.ToggleSmartGuides( ))
    ] );

    /// <summary>A presentation command that no row takes is consumed, as the switch before did.</summary>
    internal Outcome PresentationCommand( CommandCall call ) => PresentationHandlers.Run( this, call ) ?? Outcome.Consumed;
}
