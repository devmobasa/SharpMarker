using System.Collections.Frozen;
using SharpMarker.Config;

namespace SharpMarker.Interaction.Localization;

public sealed partial class TourText
{
    public static TourText English { get; } = new( )
    {
        TitleCaptions = new Dictionary<TourStepId, string>
        {
            [TourStepId.DrawAndUndo] = "Draw, then undo",
            [TourStepId.ColourAndSize] = "Colour and size",
            [TourStepId.Menus] = "Menus where you point",
            [TourStepId.FindAnything] = "Find anything",
            [TourStepId.HideAndComeBack] = "Hide and come back"
        }.ToFrozenDictionary( ),
        GoalCaptions = new Dictionary<TourGoal, string>
        {
            [TourGoal.Draw] = "Draw something",
            [TourGoal.Undo] = "Undo it",
            [TourGoal.Color] = "Change the colour",
            [TourGoal.Size] = "Change the size",
            [TourGoal.Menu] = "Open a menu",
            [TourGoal.Palette] = "Open the command palette",
            [TourGoal.Help] = "Open help",
            [TourGoal.Hide] = "Hide the overlay"
        }.ToFrozenDictionary( ),
        BodyCaptions = new Dictionary<TourStepId, string>
        {
            [TourStepId.Menus] = "Right-click for the menu, with an object's own actions on an object. The middle button opens a ring of tools and colours.",
            [TourStepId.FindAnything] = "The command palette finds any command by name, and help lists every key."
        }.ToFrozenDictionary( ),
        DiscoveryMessages = new Dictionary<DiscoveryTip, string>
        {
            [DiscoveryTip.Help] = "Find all shortcuts with {0}.",
            [DiscoveryTip.CommandPalette] = "Search commands with {0}.",
            [DiscoveryTip.QuickAccess] = "Try quick-access menus: {0}.",
            [DiscoveryTip.StatusBar] = "Click Board or Page in the status bar to switch boards and pages.",
            [DiscoveryTip.CanvasPopover] = "Open Canvas from More (…) for boards, pages, zoom and advanced controls.",
            [DiscoveryTip.ZoomChip] = "Use the zoom controls, or {0}.",
            [DiscoveryTip.TouchGestures] = "Pinch with two fingers to zoom.",
            [DiscoveryTip.ToolbarHidden] = "{0} shows the hidden toolbar."
        }.ToFrozenDictionary( ),
        PlainBody = "Pick both on the toolbar or in a menu.",
        RedBodyFormat = "Pick both on the toolbar or in a menu, or press {0} for red.",
        SizeBodyFormat = "Pick both on the toolbar or in a menu and {0} or {1} for the size.",
        BothBodyFormat = "Pick both on the toolbar or in a menu, or press {0} for red and {1} or {2} for the size.",
        DrawPlainBody = "Circle the mistake on the practice board, then undo your mark.",
        DrawAndClearBodyFormat = "Circle the mistake on the practice board, then undo your mark. {0} clears all your drawings, and undo brings them back.",
        HideWithKeyBodyFormat = "Press Escape to hide the overlay. Press {0} to open it again and see your shortcuts.",
        HidePlainBody = "Press Escape to hide the overlay. To open it again, start Wayscriber from the app launcher or its tray icon.",
        PositionFormat = "Tour · {0} of {1}",
        TipFormat = "Tip: {0} runs {1}",
        PaletteTipFormat = "Tip: press {0} and type {1}",
        TouchTapUndo = "Tap with two fingers to undo.",
        Completed = "Tour complete · Replay the tour from the command palette",
        Skipped = "Tour skipped · Replay the tour from the command palette",
        Finish = "Done",
        Next = "Next",
        Back = "Back",
        ReadyTitle = "Wayscriber is ready",
        ReadyBody = "Open the command palette to find more tools.",
        ReadyAtLogin = "Wayscriber starts at login. Open the command palette to find more tools.",
        ShowHideOverlay = "Show or hide overlay",
        Unbound = "No shortcut",
        TryAgain = "Try again",
        SetupPosition = "First run",
        PermissionTitle = "Screen Recording · 0 of 1 granted",
        PermissionBody = "Wayscriber reads your screen for screenshots and drawing tools and processes the pixels on this Mac.",
        PermissionAllow = "Allow…",
        ImportTitle = "Bring your Wayscriber 0.9 work",
        ImportCopied = "Copied the import instructions.",
        ImportCopyCommand = "Copy command",
        ImportCopyPrompt = "Copy prompt",
        ImportSkip = "Skip import",
        ImportPreviewFormat =
            "Dry run found {0} settings and {1} drawings. Your 0.9 files stay in place. Set up custom boards and old toolbar layouts by hand.",
        ImportPromptFormat = "Preview my Wayscriber 0.9 import with {1}. Show me the report and wait for my approval before running {0}.",
        IntegrationProgressFormat = "Desktop integration · {0} of {1} done",
        PracticeBoard = "Practice board",
        PracticeSample = "4 + 3 = 8",
        ContinueHintFormat = "{0} · Space",
        Skip = "Skip tour",
        GotIt = "Got it",
        BackgroundBody = "Set up the service, desktop entry and shortcut. Press Y to install the service and desktop entry now.",
        IntegrationSetup = "Set up…",
        BackgroundLater = "Set up background mode later in Settings › Background.",
        BackgroundDaemonDisabled = "Daemon mode is disabled. Enable it in Settings › Daemon first.",
        BackgroundSucceededFormat = "Background mode enabled for the next login. Service file: {0}",
        BackgroundFailedFormat = "Background mode could not be enabled: {0}"
    };
}
