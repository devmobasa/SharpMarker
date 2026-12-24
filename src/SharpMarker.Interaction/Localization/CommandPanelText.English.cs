using System.Collections.Frozen;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Localization;

public sealed partial class CommandPanelText
{
    public static CommandPanelText English { get; } = new( )
    {
        ResultGroups = new Dictionary<PaletteKind, string>
        {
            [PaletteKind.Commands] = "Commands",
            [PaletteKind.Selection] = "Selection",
            [PaletteKind.Boards] = "Boards",
            [PaletteKind.Pages] = "Pages",
            [PaletteKind.Presets] = "Presets",
            [PaletteKind.Stamps] = "Stamps",
            [PaletteKind.Colours] = "Colours",
            [PaletteKind.Sessions] = "Sessions",
            [PaletteKind.TextWeights] = "Text weights",
            [PaletteKind.Fonts] = "Fonts",
            [PaletteKind.Profiles] = "Colour profiles",
            [PaletteKind.Templates] = "Board templates",
            [PaletteKind.Layouts] = "Toolbar layouts",
            [PaletteKind.Themes] = "Interface theme",
            [PaletteKind.ZoomPositions] = "Zoom pill position",
            [PaletteKind.StatusPositions] = "Status bar position",
            [PaletteKind.HudPositions] = "Input HUD position",
            [PaletteKind.Landings] = "Palette landing",
            [PaletteKind.Languages] = "Interface language",
            [PaletteKind.DrawingAreas] = "Drawing area"
        }.ToFrozenDictionary( ),
        Touch = new Dictionary<TouchHelpKey, string>
        {
            [TouchHelpKey.TouchpadPinch] = "Touchpad pinch",
            [TouchHelpKey.LongPress] = "Long-press",
            [TouchHelpKey.OpenMenu] = "Open the menu",
            [TouchHelpKey.Title] = "Touch",
            [TouchHelpKey.OneFinger] = "One finger",
            [TouchHelpKey.DrawAndButtons] = "Draws, and taps buttons",
            [TouchHelpKey.MoveAndButtons] = "Moves the view, and taps buttons",
            [TouchHelpKey.ButtonsOnly] = "Taps buttons",
            [TouchHelpKey.Pinch] = "Pinch",
            [TouchHelpKey.Zoom] = "Zoom",
            [TouchHelpKey.TwoFingerDrag] = "Two-finger drag",
            [TouchHelpKey.MoveViewOrBoard] = "Move the view; on a board, move the board",
            [TouchHelpKey.TwoFingerTap] = "Two-finger tap",
            [TouchHelpKey.ThreeFingerTap] = "Three-finger tap",
            [TouchHelpKey.EnableGestures] = "Turn on Two-finger gestures in Settings › Drawing › Tablet and touch to pinch, move and tap."
        }.ToFrozenDictionary( ),
        Formatting = new Dictionary<TextFormattingKey, string>
        {
            [TextFormattingKey.Light] = "Light",
            [TextFormattingKey.Regular] = "Regular",
            [TextFormattingKey.Medium] = "Medium",
            [TextFormattingKey.Semibold] = "Semibold",
            [TextFormattingKey.Bold] = "Bold",
            [TextFormattingKey.Black] = "Black",
            [TextFormattingKey.Title] = "Text",
            [TextFormattingKey.Keys] = "Ctrl+B / Ctrl+I while typing",
            [TextFormattingKey.Action] = "Bold / italic",
            [TextFormattingKey.WholeBox] = "Style applies to the whole text box."
        }.ToFrozenDictionary( ),
        MonitorSwitches = new Dictionary<MonitorSwitchTextKey, string>
        {
            [MonitorSwitchTextKey.MultiMonitorOn] = "Switching monitors allowed",
            [MonitorSwitchTextKey.MultiMonitorOff] = "Switching monitors disabled",
            [MonitorSwitchTextKey.SeveralMonitorsOnNextShow] = "Across selected monitors · applies next time the overlay opens",
            [MonitorSwitchTextKey.SeveralMonitorsOffNextShow] = "One monitor at a time · applies next time the overlay opens",
            [MonitorSwitchTextKey.PagePerMonitorOn] = "Choose pages separately on each monitor",
            [MonitorSwitchTextKey.PagePerMonitorOff] = "One shared canvas across monitors",
            [MonitorSwitchTextKey.PagePerMonitorPrerequisite] = " · applies when drawing across monitors",
            [MonitorSwitchTextKey.NeedsASecondMonitor] = "Needs a second monitor",
            [MonitorSwitchTextKey.OneMonitorAtATime] = "One monitor at a time",
            [MonitorSwitchTextKey.AcrossSelectedMonitors] = "Across selected monitors",
            [MonitorSwitchTextKey.AppliesNextTime] = "Applies next time the overlay opens"
        }.ToFrozenDictionary( ),
        Paste = new Dictionary<CanvasPasteTextKey, string>
        {
            [CanvasPasteTextKey.Empty] = "The clipboard has no non-empty text to paste",
            [CanvasPasteTextKey.Unusable] = "The clipboard text cannot be pasted",
            [CanvasPasteTextKey.TextLimit] = "Text exceeds the limit of {0} characters per box; nothing was pasted",
            [CanvasPasteTextKey.NoteLimit] = "Paste as notes accepts at most {0} notes; nothing was pasted",
            [CanvasPasteTextKey.PasteHelp] = "Paste objects, images or plain text; while typing, paste into the text box",
            [CanvasPasteTextKey.NotesHelp] = "One note per non-empty line; list markers are removed and checkboxes keep their state"
        }.ToFrozenDictionary( ),
        Markdown = new Dictionary<MarkdownTextKey, string>
        {
            [MarkdownTextKey.Empty] = "There is no text to copy",
            [MarkdownTextKey.CopiedOne] = "Copied {0} text item as Markdown",
            [MarkdownTextKey.CopiedMany] = "Copied {0} text items as Markdown",
            [MarkdownTextKey.Help] = "Copy selected text, or the whole page when nothing is selected; notes and attached callouts become lists"
        }.ToFrozenDictionary( ),
        MarkdownExport = new Dictionary<MarkdownExportTextKey, string>
        {
            [MarkdownExportTextKey.PageLabel] = "Page {0}",
            [MarkdownExportTextKey.Saved] = "Saved board as Markdown: {0}",
            [MarkdownExportTextKey.Failed] = "The board could not be saved as Markdown: {0}",
            [MarkdownExportTextKey.DurabilityUnconfirmed] = "The Markdown folder was saved, but its durability could not be confirmed: {0}",
            [MarkdownExportTextKey.Disabled] = "Markdown export is disabled in config.",
            [MarkdownExportTextKey.NamesExhausted] = "All numbered Markdown folder names are taken",
            [MarkdownExportTextKey.CleanupFailed] = "Unfinished Markdown files could not be removed: {0}",
            [MarkdownExportTextKey.Help] = "Save every page's picture and text in a new folder; uses PDF picture settings; Cancel removes unfinished files"
        }.ToFrozenDictionary( ),
        Lists = new Dictionary<TextListKey, string>
        {
            [TextListKey.NoText] = "Select text boxes or notes to toggle checkboxes",
            [TextListKey.TooLong] = "There is no room for a checkbox within the text limit",
            [TextListKey.TypingHelp] = "Type - or * then Space for bullets; [ ] or [x] then Space for checkboxes. Ctrl+Z restores the typed marker",
            [TextListKey.ContinuationHelp] = "Shift+Enter continues a list, or ends an empty item. Enter finishes text. " +
                "Plain text: no hanging indent or click to tick",
            [TextListKey.ToggleHelp] =
                "Toggle the caret line's checkbox; selected text and notes toggle all boxes per shape, or add boxes to non-empty lines"
        }.ToFrozenDictionary( ),
        NoMatches = "No commands match — try fewer words",
        FilterFormat = "Filter: {0}",
        EscapeCloseScrollFormat = "{0} / Esc Close · ↑↓ Scroll",
        CloseTheCommandPaletteFirst = "Close the command palette first",
        Drawing = "Drawing",
        Actions = "Actions",
        Navigation = "Navigation",
        SearchCommands = "Search commands…",
        RunKey = "Run Enter",
        ChooseKey = "Choose Enter",
        RebindKey = "Rebind Ctrl+Enter",
        BackKey = "Back Esc",
        CloseKey = "Close Esc",
        NoCurrentValue = "None",
        RunAction = "Run",
        ChooseAction = "Choose",
        RebindAction = "Rebind",
        BackAction = "Back",
        CloseAction = "Close",
        ShowSettingAction = "Show in Settings",
        SearchSettingsFormat = "Search Settings for “{0}”",
        SearchShortcutsFormat = "Search shortcuts for “{0}”",
        ShowAllCommands = "Show all commands",
        PressKey = "Press a key or chord…",
        CompositorShortcutHint = "The system can intercept shortcuts. On Hyprland, check Settings › Keybindings.",
        UnboundKey = "No command uses this shortcut",
        NoLastNotice = "No closed notice to show",
        DefaultBinding = "Default",
        ConfiguredBinding = $"From {PathNames.ConfigJson}",
        ConflictsFormat = "Conflicts with {0}",
        CommandListSeparator = ", ",
        QuickHelp = "Quick help",
        KeyboardHelp = "Keyboard help",
        UsefulKeys = "Useful keys",
        TypeToFilter = "Type to filter",
        NoShortcutsMatchEnterSearches = "No shortcuts match · Enter searches all commands · Backspace",
        TypeToFilterScrollF1EscapeClose = "Type to filter · ↑↓ Scroll · F1 / Esc Close",
        LandingClassic = "Classic",
        LandingRocket = "Rocket",
        LandingBigRockets = "Big rockets",
        LandingOff = "Off",
        NotBound = "Not bound",
        Recent = "Recent",
        IncludeNewMonitors = "Include new monitors",
        IncludeNewMonitorsHelp = "Join the shared canvas while connected",
        RecentPages = "Recent pages",
        CloseMatches = "Close matches",
        ColourLabelFormat = "{0} · {1}",
        Choose = "Choose…",
        ShowSetting = "Ctrl+, Show in Settings",
        AllResultsFormat = "All {0} {1} ›",
        NewBoardFormat = "New board ‘{0}’",
        NewSessionFormat = "New session ‘{0}’",
        UseColourFormat = "Use {0}",
        BoardPageFormat = "Board {0} · page {1}",
        PageOnBoardFormat = "{0} › {1}",
        ThemeLight = "Light",
        ThemeDark = "Dark",
        ThemeAuto = "Auto",
        AutomaticLanguage = "Automatic",
        ProfilePrint = "Print",
        ProfileHighContrast = "High contrast",
        ProfileNormal = "Normal",
        Suggested = "Suggested",
        AllCommands = "All commands",
        ShortcutYoursFormat = "{0} · Yours",
        ShortcutDefaultFormat = "{0} · Default",
        SavedTimeFormat = "Saved {0:HH:mm}",
        VersionAvailableFormat = "Version {0} available",
        UpToDateFormat = "Up to date · {0} h ago"
    };
}
