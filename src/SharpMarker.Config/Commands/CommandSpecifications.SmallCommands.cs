using System.Collections.Immutable;

namespace SharpMarker.Config;

public static partial class CommandSpecifications
{
    private static ImmutableArray<CommandSpecification> SmallCommands( ) =>
    [
        new( new( CommandIds.AppFocusNextOutput ), CommandNames.FocusNextOutput, "Next monitor", CommandGroups.App,
            "monitor display screen output move next", ["Ctrl+Alt+Shift+ArrowRight"],
            CommandVisibility.Palette | CommandVisibility.Help ) { AllowDuringTextInput = true, AllowWhenHelpVisible = true, Forwarded = true },
        new( new( CommandIds.AppFocusPrevOutput ), CommandNames.FocusPrevOutput, "Previous monitor", CommandGroups.App,
            "monitor display screen output move previous", ["Ctrl+Alt+Shift+ArrowLeft"],
            CommandVisibility.Palette | CommandVisibility.Help ) { AllowDuringTextInput = true, AllowWhenHelpVisible = true, Forwarded = true },
        new( new( CommandIds.BoardsSwitchRecent ), CommandNames.BoardSwitchRecent, "Recent board", CommandGroups.Boards,
            "switch back last board", [], CommandVisibility.Palette | CommandVisibility.Help ) { AllowDuringTextInput = true },
        new( new( CommandIds.AppOpenCaptureFolder ), CommandNames.OpenCaptureFolder, "Open capture folder", CommandGroups.App,
            "screenshot save directory file manager", ["Ctrl+Alt+O"], CommandVisibility.Palette | CommandVisibility.Help ) { AllowDuringTextInput = true },
        new( new( CommandIds.AppOpenConfiguratorKeybindings ), CommandNames.OpenConfiguratorKeybindings, "Edit shortcuts…", CommandGroups.App,
            "settings rebind keybindings hotkeys", [], CommandVisibility.Palette | CommandVisibility.Help ) { AllowDuringTextInput = true },
        new( new( CommandIds.AppOpenConfiguratorBoards ), CommandNames.OpenConfiguratorBoards, "Edit board defaults…", CommandGroups.App,
            "settings board templates", [], CommandVisibility.Palette | CommandVisibility.Help ) { AllowDuringTextInput = true },
        new( new( CommandIds.AppOpenConfiguratorPresets ), CommandNames.OpenConfiguratorPresets, "Edit presets & colours…", CommandGroups.App,
            "settings presets quick colours palettes slots styles", [], CommandVisibility.Palette | CommandVisibility.Help ) { AllowDuringTextInput = true },
        new( new( CommandIds.AppOpenConfiguratorOnboardingHints ), CommandNames.OpenConfiguratorOnboardingHints, "Tip settings…", CommandGroups.App,
            "settings onboarding hints guidance", [], CommandVisibility.Palette | CommandVisibility.Help ) { AllowDuringTextInput = true },
        new( new( CommandIds.AppOpenWhatsNew ), CommandNames.OpenWhatsNew, "What's new…", CommandGroups.App,
            "whats new changes updates release notes", [], CommandVisibility.Palette ) { AllowDuringTextInput = true, AllowWhenHelpVisible = true },
        new( new( CommandIds.AppOpenInputHudSettings ), CommandNames.OpenInputHudSettings, "Input HUD settings…", CommandGroups.App,
            "settings keys keystrokes clicks chips screencast position delay duration fade font", [],
            CommandVisibility.Palette | CommandVisibility.Help ) { AllowDuringTextInput = true },
        new( new( CommandIds.AppOpenClickHighlightSettings ), CommandNames.OpenClickHighlightSettings, "Click highlight settings…", CommandGroups.App,
            "settings clicks rings pointer presses radius colour color duration", [],
            CommandVisibility.Palette | CommandVisibility.Help ) { AllowDuringTextInput = true },
        new( new( CommandIds.AppOpenSessionSettings ), CommandNames.OpenSessionSettings, "Session settings…", CommandGroups.App,
            "settings session save restore resume autosave backup persistence", [],
            CommandVisibility.Palette | CommandVisibility.Help ) { AllowDuringTextInput = true },
        new( new( CommandIds.AppInterfaceLanguage ), CommandNames.OpenInterfaceLanguage, "Interface language…", CommandGroups.App,
            UiLanguageNames.RecoveryAliases, [], CommandVisibility.Palette | CommandVisibility.Help )
        {
            AllowDuringTextInput = true,
            InvariantAliases = UiLanguageNames.RecoveryAliases,
            ShowInHelpWithoutBinding = true
        },
        new( new( CommandIds.ToolResetDefaults ), CommandNames.ClearSavedToolState, "Reset tool defaults", CommandGroups.Tools,
            "clear saved tool state config defaults colours sizes options", [], CommandVisibility.Palette | CommandVisibility.Help ),
        new( new( CommandIds.StyleIncreasePenSmoothing ), CommandNames.IncreasePenSmoothing, "More pen smoothing", CommandGroups.Style,
            "pen feel smoothing smooth steady shake stroke more increase", [], CommandVisibility.Palette | CommandVisibility.Help ),
        new( new( CommandIds.StyleDecreasePenSmoothing ), CommandNames.DecreasePenSmoothing, "Less pen smoothing", CommandGroups.Style,
            "pen feel smoothing smooth exact raw stroke less decrease", [], CommandVisibility.Palette | CommandVisibility.Help ),
        new( new( CommandIds.StyleIncreaseShapeRecognitionSensitivity ), CommandNames.IncreaseShapeRecognitionSensitivity,
            "More forgiving shape detection", CommandGroups.Style, "pen feel shape pen detection recognition sensitivity forgiving rough increase", [],
            CommandVisibility.Palette | CommandVisibility.Help ),
        new( new( CommandIds.StyleDecreaseShapeRecognitionSensitivity ), CommandNames.DecreaseShapeRecognitionSensitivity,
            "Stricter shape detection", CommandGroups.Style, "pen feel shape pen detection recognition sensitivity precise strict decrease", [],
            CommandVisibility.Palette | CommandVisibility.Help ),
        new( new( CommandIds.StyleToggleFill ), CommandNames.ToggleFill, "Fill", CommandGroups.Style,
            "toggle fill filled solid shape interior rectangle ellipse polygon", [],
            CommandVisibility.Menu | CommandVisibility.Palette | CommandVisibility.Help ),
        new( new( CommandIds.ShareCopyAndSaveCanvasPng ), CommandNames.CopyAndSaveCanvasPng, "Copy and save canvas PNG", CommandGroups.Share,
            "export canvas png image clipboard file both copy save", [], CommandVisibility.Menu | CommandVisibility.Palette | CommandVisibility.Help ),
        new( new( CommandIds.AppShowActivity ), CommandNames.ShowActivity, "Show activity", CommandGroups.App,
            "background jobs history progress tasks notifications", [],
            CommandVisibility.Palette ) { AllowDuringTextInput = true, AllowWhenHelpVisible = true },
        new( new( CommandIds.AppReportProblem ), CommandNames.ReportProblem, "Report a problem", CommandGroups.App,
            "bug diagnostics screenshot logs support", [], CommandVisibility.Palette | CommandVisibility.Help ),
        new( new( CommandIds.AppCopyDebugInfo ), CommandNames.CopyDebugInfo, "Copy debug info", CommandGroups.App,
            "diagnostics doctor bug report issue support troubleshoot version protocols clipboard", [],
            CommandVisibility.Palette ) { AllowDuringTextInput = true, AllowWhenHelpVisible = true },
        new( new( CommandIds.AppOpenLogFolder ), CommandNames.OpenLogFolder, "Open log folder", CommandGroups.App,
            "diagnostics log files explorer directory troubleshooting", [], CommandVisibility.Palette ) { AllowDuringTextInput = true, Bindable = false }
    ];
}
