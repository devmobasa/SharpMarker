using Wayscriber.Config;
using ConfigTokens = global::Wayscriber.Config;
using LocalNames = Wayscriber.Configurator.SettingsCatalogNames;

namespace Wayscriber.Configurator;

/// <summary>The English section descriptions and setting metadata, keyed by their configuration paths.</summary>
public sealed partial class EnglishSettingsText : SettingsText
{
    private static readonly Dictionary<string, string> Sections = new( StringComparer.Ordinal )
    {
        [RenderProfileNames.Section] = "Choose final-render RGB mappings for the canvas, chrome and exports. The drawing keeps its original colours.",
        [LocalNames.Overlay] = "How the overlay opens, the monitors it covers, its status bar and badges, the palette and presenting.",
        [LocalNames.Toolbar] = "The floating toolbar's layout, contents and position.",
        [LocalNames.InputHud] = "Chips that show the keys and clicks the overlay receives, for screencasts and teaching.",
        [LocalNames.ClickHighlight] = "Expanding rings that show presses on the canvas, for screencasts and teaching.",
        [LocalNames.Passthrough] = "How passthrough shows where input goes, and what drawing in it uses.",
        [LocalNames.Drawing] = "Ink, text and shapes for new drawings, the eraser, history and replays, and drag tools.",
        [LocalNames.Tablet] = "Native tablet input and pressure, and touchscreen gestures, pinch to zoom and finger drawing.",
        [LocalNames.Capture] = "Where screenshots go and how the screen is captured.",
        [LocalNames.Pdf] = "Page layout and optional labels for Save page, Save board and Save all boards as PDF.",
        [PropertyNames.Background] = "Install or undo this user’s background service and application entry. Actions apply immediately.",
        [LocalNames.Daemon] = "The background service that shows the overlay on a signal.",
        [LocalNames.Performance] = "How the overlay renders and presents frames.",
        [LocalNames.Session] = "Keeping drawings between runs.",
        [LocalNames.Boards] = "The board a new session opens on, the most boards it holds, and templates to make boards from.",
        [LocalNames.Presets] = "Quick-colour palettes, the five preset slots and named presets, saved with the settings in the style library.",
        [ConfigTokens.PropertyNames.Keybindings] = "Click a shortcut to record a new one, or + to add one. A shortcut another command uses asks first.",
        [LocalNames.Logging] = "Diagnostics that Wayscriber records while it runs.",
        [ConfiguratorSections.Diagnostics] = "What Wayscriber can use on this system: build, desktop, Wayland protocols, portals, tools, " +
            "background service and files. Copy debug info for a bug report.",
        [ConfiguratorSections.WhatsNew] = "See the changes in this release and open each feature."
    };

    private const string ServiceRemovalExplanation = "To remove the service, close these Settings and run wayscriber --remove-service in a terminal, " +
        "or open the standalone Configurator. Stopping the service can close the Settings window it opened before undo finishes.";

    private const string BackgroundExplanation = "Service setup enables and starts Wayscriber by default. Install service only does not enable or start it. " +
        "Removal stops and disables the managed service and undoes its file. Unmanaged service units refuse installation. " +
        "Existing desktop entries are backed up; edited files refuse removal. Remove before installing changed integration files. " +
        "The desktop entry supplies app ID wayscriber for desktop portals. No compositor configuration is written.";

    private static readonly Dictionary<string, SettingText> Settings = new( StringComparer.Ordinal )
    {
        [RenderProfileNames.Section + "." + RenderProfileNames.ActiveKey] =
            new( "Starting profile, instead of the one under Overlay; Normal turns remapping off.", Label: "Active profile" ),
        [RenderProfileNames.Section + "." + RenderProfileFields.Canvas] =
            new( "Remap drawings, board backgrounds, images and canvas previews.", Label: "Apply to canvas" ),
        [RenderProfileNames.Section + "." + RenderProfileFields.Ui] =
            new( "Remap overlay chrome with a custom profile; built-ins keep chrome unchanged.", Label: "Apply to UI" ),
        [RenderProfileNames.Section + "." + RenderProfileFields.Export] =
            new( "Off keeps original colours; Active follows the selected profile; Profile uses the ID below.", Label: "Export" ),
        [RenderProfileNames.Section + "." + RenderProfileNames.ExportProfileKey] =
            new( "Used only when Export is Profile, independently of canvas and UI switches.", Label: "Export profile" ),
        [RenderProfileNames.Section + "." + RenderProfileNames.ProfilesKey] =
            new( "Normal, Print, High contrast and custom samples. Edit, duplicate, delete, undo and reset overrides with From → To swatches.",
                Label: "Custom profiles" ),
        [LocalNames.OverlayDefaultMode] = new( "Background of a new session, while Boards names no start board." ),
        [SpotlightSettingNames.MagnificationPath] =
            new( $"Starting magnification, {SettingRangeText.Of( SpotlightSettingNames.MagnificationPath )}×. Freeze a live desktop to magnify it.", "×",
                "Spotlight magnification" ),
        [SpotlightSettingNames.DimOpacityPath] =
            new( $"Darkness outside the opening, {SettingRangeText.Of( SpotlightSettingNames.DimOpacityPath )}. " +
                "Preview spotlight dimming, feather and magnification below.",
                Label: "Spotlight dim opacity" ),
        [SpotlightSettingNames.FeatherPath] =
            new( $"Softness of the spotlight edge, {SettingRangeText.Of( SpotlightSettingNames.FeatherPath )}. Zero keeps its sharp edge.",
                Label: "Spotlight feather" ),
        [DragSettingNames.HintsPath] = new( "Show a tool badge beside the pointer while a drag modifier is held.", Label: "Drag tool hints" ),
        [DragSettingNames.ShapeDragModifierKeysPath] =
            new( "Use colour and +/- keys with Ctrl/Shift held during shape drags.", Label: "Ctrl/Shift style keys" ),
        [HoldHintSettingNames.Path] = new(
            "Hold Ctrl to reveal toolbar shortcuts, or Ctrl+Shift for board numbers, after a brief pause.", Label: "Hold to reveal shortcuts" ),
        [LocalNames.OverlayShowStatusBar] = new( "Show the status pill. What it shows is below; its corner, font and colours are in Status bar look." ),
        [FrozenBadgeNames.Path] = new( "Show the Frozen / Go live chip while the desktop is held. Go live commands and keys still work when hidden.",
            Label: "Frozen chip" ),
        [LocalNames.OverlayShowFloatingBadge] = new( "Show the current board and page in a floating badge when the status bar is hidden." ),
        [LocalNames.OverlayFloatingBadgeAlways] = new( "Show the floating badge alongside the status bar too." ),
        [LocalNames.OverlayFloatingBadgePosition] = new( "Corner for the badge, clear of the toolbar, status bar and zoom controls." ),
        [LocalNames.OverlayShowZoomPill] =
            new( "Show the zoom pill in its configured corner. Without it the zoom shows in the status line, or in the corner badge when that is hidden." ),
        [LocalNames.OverlayAnimatePalette] = new( "Land the command palette on four small thrusters when it opens.", Label: "Animate the palette" ),
        [LocalNames.OverlayPaletteLanding] = new( "How the palette lands. Try each one with Palette landing › in the palette." ),
        [LocalNames.OverlayPaletteScale] =
            new( "How large the palette is drawn. While it is open, Ctrl+= and Ctrl+- change this, as does Ctrl with the wheel, and Ctrl+0 resets it.",
                Label: "Palette size" ),
        [LocalNames.OverlayPaletteRows] =
            new( "The most rows the palette shows at once, which sets its height. It scrolls for the rest, and fits fewer when it is too large for them." ),
        [LocalNames.OverlayPaletteNoticeMs] = new( "How long the status line names a command run from the palette. 0 names none.", "ms", "Palette notice" ),
        [LocalNames.OverlayContextMenu] = new( "Open the canvas menu with a right-click or the context key; off, a right-click does nothing.",
            Label: "Context menu" ),
        [LocalNames.OverlayColorProfile] =
            new( "Legacy starting profile, used when Colour profiles has no active choice. Export colours follow the Colour profiles export selector." ),
        [LocalNames.OverlayOnboardingHints] =
            new( "Allow the first-run tour, discovery tips and shortcut coaching. Replay the tour still works when this is off." ),
        [LocalNames.OverlayControlsDodge] =
            new( "Slide the toolbar, status line and other floating controls aside while a stroke passes near them, and back " + "after it.",
                Label: "Controls dodge the pen" ),
        [LocalNames.OverlayCopyFlash] =
            new( "Briefly outline what Copy, Cut, Copy text from screen or a screenshot copied to the clipboard took.", Label: "Flash on copy" ),
        [LocalNames.OverlayPreferredOutput] = new( "Output name, such as DP-1. Empty uses the focused output." ),
        [LocalNames.OverlayMultiMonitor] = new( "Allow Next monitor and Previous monitor to move the overlay between connected outputs." ),
        [LocalNames.OverlayUseSeveralMonitors] = new( "Draw across selected monitors instead of one monitor at a time. Applies next time the overlay opens." ),
        [LocalNames.OverlayPagePerMonitor] = new(
            "When drawing across monitors, open Boards and pages on each screen to choose its board or page. " +
            "Monitors showing the same page share its drawing." ),
        [LocalNames.OverlayShowActiveOutput] = new( "Show the current output name in the status line when several monitors are connected." ),
        [LocalNames.OverlayShowActiveOutputAlways] = new( "Show the current output name even with only one monitor connected." ),
        [LocalNames.OverlayLaserColor] = new( "Ink the Laser leaves. It does not follow the pen's colour.", Label: "Laser ink colour" ),
        [LocalNames.OverlayLaserWidth] = new( "Width of the ink's bright core. Its glow is about three times as wide.", "px", "Laser ink width" ),
        [LocalNames.OverlayLaserHoldMs] = new( "How long the ink stays after the last stroke ends, before it fades.", "ms", "Laser ink hold" ),
        [LocalNames.OverlayLaserFadeMs] = new( "How long the ink takes to fade. 0 removes it at once after the hold.", "ms", "Laser ink fade" ),
        [LocalNames.ToolbarEnabled] = new( "Use the full toolbar; off, a small strip of buttons takes its place." ),
        [StrokeControlNames.Path] =
            new( "Show Pen feel in a panel, inline meters or minus/value/plus steppers.", Label: "Pen feel controls" ),
        [SettingNames.ToolbarLayout] = new( "How many tools and controls the toolbar shows." ),
        [LocalNames.ToolbarDisplay] = new( "What a visible toolbar shows: the full bar; Micro, a Restore tab at the top; or nothing." ),
        [LocalNames.ToolbarVisible] = new( "Whether the toolbar shows. The toolbar key changes it, and Remember state keeps the last choice." ),
        [LocalNames.ToolbarPinned] = new( "Keep the toolbar in place; unpin it to drag it." ),
        [ToolbarNames.ScaleSetting] = new( "Size of the toolbar, style row and popovers, in addition to output scaling.", "×", "Scale" ),
        [LocalNames.ToolbarIdleFade] =
            new( "Dim the toolbar four seconds after the last stroke; it comes back when the pointer reaches it.", Label: "Dim when idle" ),
        [LocalNames.ToolbarUseIcons] = new( "Show icons instead of text labels." ),
        [LocalNames.ToolbarShortcutHints] = new( "Show each button's key under its icon.", Label: "Shortcut keys" ),
        [LocalNames.ToolbarQuickColors] = new( "Show colour swatches for stroke tools." ),
        [LocalNames.ToolbarPresets] = new( "Show the style preset buttons." ),
        [LocalNames.ToolbarStepSection] = new( "Show the Step undo and Step redo buttons and their counts in More › Canvas.", Label: "Step buttons" ),
        [LocalNames.ToolbarStepDelay] = new( "Show the shared playback pace slider in More › Canvas.", Label: "Delay slider" ),
        [LocalNames.ToolbarHistory] = new( "Show Undo, Redo and the region screenshot on the toolbar; More lists them when hidden." ),
        [LocalNames.ToolbarShowToolPreview] = new( "Show the current tool, its colour and its width in a bubble beside the pointer.", Label: "Tool preview" ),
        [PresetNoticeNames.Path] = new( "Show success notices when using or saving presets. Errors still show. The overlay choice is remembered.",
            Label: "Preset notices" ),
        [LocalNames.ToolbarRememberState] = new( "Keep toolbar changes made on the overlay between runs." ),
        [LocalNames.ToolbarShowAtStart] =
            new( "Open the overlay with the toolbar as Visible and Display leave it. Off, it opens hidden each time, and the toolbar key shows it.",
                Label: "Show at start" ),
        [LocalNames.ToolbarPositionX] = new( "Across the output: 0 % is the left edge, 100 % the right.", Label: "Horizontal position" ),
        [LocalNames.ToolbarPositionY] = new( "How far down the output the toolbar sits: 0 % is the top edge, 100 % the bottom.", Label: "Vertical position" ),
        [LocalNames.ToolbarHiddenItems] = new( "Choose which toolbar items each layout shows; click a name to set every layout.", Label: "Visible items" ),
        [LocalNames.ToolbarItemOrder] = new( "Move tools earlier or later; the list shows the tools of every layout.", Label: "Tool order" ),
        [LocalNames.InputHudEnabled] = new( "Show the chips when the overlay opens; Ctrl+Shift+K turns them on or off.", Label: "Show input HUD" ),
        [LocalNames.InputHudPosition] = new( "Where the row of chips sits." ),
        [LocalNames.InputHudShowMouse] = new( "Also show mouse buttons and wheel turns.", Label: "Show mouse" ),
        [LocalNames.InputHudShowBareModifiers] = new( "Show Ctrl, Shift, Alt and Super presses on their own." ),
        [LocalNames.InputHudDisplayMs] = new( "How long a chip stays after its last press, before it fades.", "ms", "Display time" ),
        [LocalNames.InputHudFadeMs] = new( "How long chips take to fade. 0 removes them at once after the display time.", "ms", "Fade time" ),
        [LocalNames.InputHudFontSize] = new( "Chip label size. The row grows to fit the labels. Preview the input HUD chips below.", "px" ),
        [LocalNames.InputHudMaxEntries] = new( $"Most chips shown at once, {SettingRangeText.Of( LocalNames.InputHudMaxEntries )}.", Label: "Most chips" ),
        [LocalNames.InputHudCombineRepeats] = new( "Count a repeated key on one chip, such as Z ×3." ),
        [LocalNames.ClickHighlightEnabled] = new( "Start with click rings on. The overlay switch remembers its choice.", Label: "Show click highlights" ),
        [LocalNames.ClickHighlightRadius] = new(
            "Final ring radius. A ring expands from one quarter of this size. Preview click highlights below; Replay restarts the ring.", "px" ),
        [LocalNames.ClickHighlightOutlineThickness] = new( "Width of the ring's outline.", "px" ),
        [LocalNames.ClickHighlightDurationMs] = new( "How long a ring expands and fades after a press.", "ms", "Duration" ),
        [LocalNames.ClickHighlightFillColor] = new( "Colour inside each click ring. Transparent fill leaves only the outline." ),
        [LocalNames.ClickHighlightOutlineColor] = new( "Colour of the expanding outline around each click." ),
        [LocalNames.ClickHighlightUsePenColor] = new( "Use the pen's RGB for both colours, keeping each configured opacity." ),
        [LocalNames.PassthroughChip] = new( "The chip that says where input goes: full, a compact pill, or hidden (leave with a binding or the CLI)." ),
        [LocalNames.PassthroughChipPosition] = new( "Where the chip sits.", Label: "Chip position" ),
        [LocalNames.PassthroughDrawTool] = new( "What drawing in passthrough uses; an active Laser stays the Laser.", Label: "Drawing tool" ),
        [LocalNames.PassthroughNotice] = new( "Say where input goes and how to leave when passthrough starts.", Label: "Entry notice" ),
        [LocalNames.PassthroughScrollPassthrough] = new(
            "Over a transparent, un-frozen, un-zoomed overlay outside click-through passthrough, send plain wheel and touchpad scroll to the window below. " +
            "Alt+wheel still changes stroke width and Shift+wheel still sizes text. " +
            "Needs zwlr_virtual_pointer_manager_v1 (wlroots, Hyprland, niri) or KWin's org_kde_kwin_fake_input; " +
            "GNOME and COSMIC keep scrolling in Wayscriber. " +
            "Applies on the next overlay showing.", Label: "Scroll window below" ),
        [LocalNames.OverlayPresenterHideStatusBar] =
            new( "Hide the status line, the zoom pill and the floating badge while presenting.", Label: "Hide status bar" ),
        [LocalNames.OverlayPresenterHideToolPreview] = new( "Hide the tool preview beside the pointer while presenting.", Label: "Hide tool preview" ),
        [LocalNames.OverlayPresenterHideToolbar] = new( "Hide the toolbar while presenting.", Label: "Hide toolbar" ),
        [LocalNames.OverlayPresenterToolbarMode] =
            new( "What hiding the toolbar leaves: nothing, or its Restore chip. A hidden toolbar stays hidden.", Label: "Toolbar while presenting" ),
        [LocalNames.OverlayPresenterCloseHelp] =
            new( "Close Help when Presenter mode starts. Other menus and panels close either way.", Label: "Close help on entry" ),
        [LocalNames.OverlayPresenterClickHighlights] =
            new( "Turn click highlights on while presenting, and off again afterwards.", Label: "Force click highlights on" ),
        [LocalNames.OverlayPresenterInputHud] =
            new( "Turn the input HUD on while presenting, and off again afterwards.", Label: "Force input HUD on" ),
        [LocalNames.OverlayPresenterToolBehavior] =
            new( "Keep the tool, turn the Laser on, or turn it on and lock it: presses only show click highlights.", Label: "Tool behaviour" ),
        [LocalNames.OverlayPresenterNotice] = new( "Say so in a notice when Presenter mode starts and ends.", Label: "Enter and exit notice" ),
        [LocalNames.OverlayTimerMinutes] =
            new( $"Length of the presenter timer, {SettingRangeText.Of( LocalNames.OverlayTimerMinutes )} minutes.", Label: "Timer length" ),
        [LocalNames.OverlayTimerPosition] = new( "Corner for the timer, clear of the toolbar and status line.", Label: "Timer corner" ),
        [LocalNames.OverlayTimerStartsWithPresenter] =
            new( "Show the timer and start it from full when Presenter mode starts, and pause it when Presenter mode ends.",
                Label: "Start with Presenter mode" ),
        [LocalNames.UiTheme] = new( "Colours of the toolbar, menus, panels and status line. Auto follows the desktop portal. Settings itself stays dark.",
            Label: "Theme" ),
        [UiAccentNames.Path] = new( "Default blue, the desktop accent, or a hex colour. Low-contrast colours use the default.", Label: "Accent" ),
        [LocalNames.UiReducedMotion] =
            new( "On stops chrome animations. Auto follows the desktop portal's reduced-motion preference.", Label: "Reduced motion" ),
        [LocalNames.DrawingDefaultColor] = new( "Stroke colour for new drawings." ),
        [LocalNames.Drawing + ConfiguratorFieldNames.Separator + ArrowSettingNames.HeadLength] =
            new( "Minimum head length for new arrows. The head also grows to three times the stroke width.", "px", "Head length" ),
        [LocalNames.Drawing + ConfiguratorFieldNames.Separator + ArrowSettingNames.HeadAngle] =
            new( FormattableString.Invariant(
                $"Head half-angle for new arrows, {ArrowConfigLimits.MinimumHeadAngleDegrees}–{ArrowConfigLimits.MaximumHeadAngleDegrees}°." ),
                "°", "Head angle" ),
        [LocalNames.Drawing + ConfiguratorFieldNames.Separator + ArrowSettingNames.Style] =
            new( "Starting shape for new arrows; existing arrows keep their style.", Label: "Style" ),
        [LocalNames.Drawing + ConfiguratorFieldNames.Separator + ArrowSettingNames.Heads] =
            new( "Ends with arrowheads; Both is a double-headed arrow.", Label: "Heads" ),
        [DragSettingNames.DrawingPrefix + DragSettingNames.DragTool] =
            new( "Plain left drag with Pen selected. Other selected tools keep their plain drag.", Label: "Plain drag" ),
        [DragSettingNames.DrawingPrefix + DragSettingNames.ShiftDragTool] =
            new( "Temporary left-drag tool while Shift is held with Pen, Shape Pen, Line, Arrow, Rectangle or Ellipse.", Label: "Shift + drag" ),
        [DragSettingNames.DrawingPrefix + DragSettingNames.CtrlDragTool] =
            new( "Temporary left-drag tool while Ctrl is held; takes priority over Shift and Tab.", Label: "Ctrl + drag" ),
        [DragSettingNames.DrawingPrefix + DragSettingNames.CtrlShiftDragTool] =
            new( "Temporary left-drag tool while Ctrl and Shift are held; takes priority over Tab.", Label: "Ctrl + Shift + drag" ),
        [DragSettingNames.DrawingPrefix + DragSettingNames.TabDragTool] =
            new( "Temporary left-drag tool while Tab alone is held. Applies to the next drag after saving.", Label: "Tab + drag" ),
        [DragSettingNames.DrawingPrefix + DragSettingNames.DragTools] =
            new( "Default on left uses the drag tools above. On right it keeps the context menu; on middle it keeps the radial menu or zoom pan. " +
                 "A colour applies only to its gesture. Polygon draws a generated polygon, never freeform.", Label: "Per-button mappings" ),
        [LocalNames.TabletEnabled] = new(
            "Native pen input adds pressure, pen buttons and the eraser end. Takes effect the next time the overlay opens.",
            Label: "Native tablet input (experimental)" ),
        [LocalNames.TabletPressure] = new( "Vary Pen and Shape Pen width with pressure. Highlighter keeps its chosen width. Applies to the next stroke.",
            Label: "Pressure changes width" ),
        [LocalNames.TabletAutoEraser] = new( "Erase while the eraser end is near. Applies the next time the pen approaches the overlay.",
            Label: "Use eraser end" ),
        [LocalNames.TabletMinimumWidth] = new(
            string.Format( System.Globalization.CultureInfo.InvariantCulture,
                "Lightest pressure as a percentage of the chosen Pen width, {0}–{1}%. Applies to the next stroke.",
                TabletLimits.MinimumWidthPercent, TabletLimits.FullWidthPercent ), "%", "Lightest touch width" ),
        [LocalNames.DrawingDefaultThickness] = new( "Starting stroke width, within the limits below.", "px" ),
        [LocalNames.DrawingMinThickness] = new( "Thinnest width the size controls allow.", "px" ),
        [LocalNames.DrawingMaxThickness] = new( "Thickest width the size controls allow.", "px" ),
        [LocalNames.DrawingFontFamily] = new( "Font family for new text, such as Sans." ),
        [LocalNames.DrawingFontCycle] =
            new( "Families for Next/Previous font, in cycle order. Empty disables cycling; unknown fonts are skipped." ),
        [LocalNames.DrawingFontSize] = new( "Starting size for new text.", "px" ),
        [LocalNames.DrawingSmoothingPasses] = new( "Pen smoothing when a stroke ends, from Off to Maximum; Off keeps the raw ink. Pen feel sets it too." ),
        [LocalNames.DrawingHighlighterOpacity] =
            new( $"Starting opacity of the highlighter, {SettingRangeText.Of( LocalNames.DrawingHighlighterOpacity )}; its opacity commands step it.",
                Label: "Highlighter opacity" ),
        [LocalNames.DrawingPolygonSides] =
            new( $"Sides of new regular polygons, {SettingRangeText.Of( LocalNames.DrawingPolygonSides )}.", Label: "Polygon sides" ),
        [LocalNames.DrawingStampSize] = new( "The size of a stamp placed with a click; dragging sets it for that stamp.", "px", "Stamp size" ),
        [LocalNames.DrawingArrowsAttach] =
            new( "An arrow drawn from or to a shape attaches to it and follows it. Hold Alt to draw freely.", Label: "Attach arrows to shapes" ),
        [LocalNames.DrawingSmartGuides] =
            new( "Moving or resizing snaps to other shapes' edges and centres and to the page's, with a guide line. Hold Alt to move freely.",
                Label: "Smart guides" ),
        [LocalNames.DrawingRedactionStyle] = new( "Starting style for new redactions; existing redactions keep theirs.", Label: "Redaction style" ),
        [LocalNames.DrawingEraserMode] = new( "What the eraser removes when a session starts: whole objects, or the ink under it.", Label: "Eraser" ),
        [LocalNames.DrawingEraserSize] = new( "Starting eraser width; 0 follows the pen at four times its default thickness.", "px", "Eraser size" ),
        [LocalNames.DrawingEraserShape] = new( "The pixel eraser's brush when a session starts: round, or a rectangle, a square upright on the screen.",
            Label: "Eraser brush" ),
        [LocalNames.DrawingFillShapes] = new( "New rectangles, ellipses, polygons and Shape Pen shapes start filled with their colour.",
            Label: "Fill new shapes" ),
        [LocalNames.DrawingFontWeight] =
            new( $"Weight of new text, {SettingRangeText.Of( LocalNames.DrawingFontWeight )}: 400 is regular and 700 bold.", Label: "Text weight" ),
        [LocalNames.DrawingFontItalic] = new( "New text starts italic.", Label: "Italic text" ),
        [LocalNames.DrawingTextBackground] = new( "New text sits on a translucent box that contrasts with the default colour.",
            Label: "Text background" ),
        [LocalNames.DrawingTextHalo] = new( "New text has a contrasting outline, so it reads over busy windows.", Label: "Text halo" ),
        [LocalNames.DrawingTextHaloColor] =
            new( "What text halos contrast with: the text's colour, or what lies under the text, a board, picture or frozen desktop.",
                Label: "Text halo colour" ),
        [LocalNames.DrawingShapeRecognitionFeedback] = new( "The Shape Pen briefly names the shape it recognized.", Label: "Name recognized shapes" ),
        [LocalNames.DrawingUndoLimit] = new( $"Undo steps kept for each page, {SettingRangeText.Of( LocalNames.DrawingUndoLimit )}.", Label: "Undo steps" ),
        [LocalNames.DrawingHitTolerance] = new( "How near a click must land to a shape to select or erase it.", "px", "Click tolerance" ),
        [LocalNames.DrawingRecognitionSensitivity] =
            new( "How readily Shape Pen recognizes shapes, from Precise to Very forgiving. Pen feel sets it too." ),
        [LocalNames.DrawingShapeRecognitionPaperSnap] =
            new( "Shape Pen puts lines, rectangles, ovals and triangles on a board's grid, dots, ruled lines or isometric paper when drawn near it.",
                Label: "Snap Shape Pen to board paper" ),
        [LocalNames.DrawingShowShapeSize] =
            new( "Show a small badge by the pointer with a shape's width and height, or a line's length, as a measure readout of its dimensions.",
                Label: "Show size while drawing shapes" ),
        [LocalNames.DrawingReplayStepMs] =
            new( "Pause between steps when a drawing replays, or Undo all, Redo all, Step undo or Step redo plays step by step.", "ms", "Replay pace" ),
        [LocalNames.DrawingReplayHoldFirstSeconds] = new( "How long a saved replay stays on its first frame.", "s", "Hold first frame" ),
        [LocalNames.DrawingReplayHoldLastSeconds] = new( "How long a saved replay stays on its last frame.", "s", "Hold last frame" ),
        [LocalNames.DrawingReplaySize] =
            new( "How big a saved replay is. Automatic is at most 1920 pixels across for an MP4 and 960 for a GIF; the others set its height.",
                Label: "Saved replay size" ),
        [LocalNames.DrawingReplayLivePage] =
            new( "What a saved replay shows behind a live page's drawing. Only a GIF can be transparent; an MP4 goes on white.",
                Label: "Live page background" ),
        [LocalNames.DrawingReplayPacing] =
            new( "How long each step of a replay lasts: all the same, or as long as it took to draw, kept between 0.1 and 2 seconds.", Label: "Replay pacing" ),
        [LocalNames.DrawingReplayPageTransition] =
            new( "How a replay of a board goes from one page to the next, on screen and in a saved file: a half-second fade, or straight across.",
                Label: "Between pages" ),
        [LocalNames.DrawingReplayAnimateStrokes] =
            new( "Let each line draw itself along its path in a replay and a saved file, instead of appearing whole. Reduced motion turns it off on screen.",
                Label: "Animate strokes" ),
        [LocalNames.DrawingReplayLastSteps] = new( "How many steps the replay player's Last steps range covers.", Label: "Steps in Last steps" ),
        [LocalNames.DrawingReplayLastMinutes] = new( "How many minutes the replay player's Last minutes range covers.", Label: "Minutes in Last minutes" ),
        [LocalNames.DrawingCustomUndoSteps] =
            new( $"Steps Step undo takes back, one at the replay pace, {SettingRangeText.Of( LocalNames.DrawingCustomUndoSteps )}.",
                Label: "Steps per Step undo" ),
        [LocalNames.DrawingCustomRedoSteps] =
            new( $"Steps Step redo brings back, one at the replay pace, {SettingRangeText.Of( LocalNames.DrawingCustomRedoSteps )}.",
                Label: "Steps per Step redo" ),
        [LocalNames.DrawingStrokeHalo] =
            new(
                "A contrasting rim under pen strokes and shapes so ink reads on any background: on always, or auto only where it is hard to see. " +
                "Highlighters get none; text keeps its own.", Label: "Halo around ink" ),
        [LocalNames.CaptureEnabled] = new( "Allow screenshots and screen capture." ),
        [LocalNames.CaptureScreenshotDirectory] = new( "Folder for saved screenshots. ~ and variables expand." ),
        [LocalNames.CaptureFilenameTemplate] = new( "File name without extension; %Y-%m-%d inserts the date, {page} the page and {board} its board." ),
        [LocalNames.CapturePdfFilenameTemplate] =
            new( "PDF file name without extension; {scene} is what it holds, {board} its board and {page} its page." ),
        [LocalNames.CaptureFormat] = new( "Image format for saved screenshots." ),
        [LocalNames.CaptureCopyToClipboard] = new( "Also copy each screenshot to the clipboard." ),
        [LocalNames.CaptureRegionReview] =
            new( "Review native region screenshots by default; turn off for direct delivery. Explicit review requires native capture.",
                Label: "Review regions" ),
        [LocalNames.CaptureIncludeDrawings] =
            new( "Include committed drawings in screenshots and start the region review toggle on.", Label: "Include drawings" ),
        [LocalNames.CaptureShowRegionSizeReadout] =
            new( "Show the pointer's position before a drag, then the size of the region or window the picker would take.",
                Label: "Region size readout" ),
        [LocalNames.CaptureShowRegionLegend] = new( "Show the region picker's key legend until the first drag.", Label: "Region legend" ),
        [LocalNames.CaptureShowRegionLoupe] =
            new( "Show a magnified pixel grid beside the pointer while a region is dragged.", Label: "Region loupe" ),
        [LocalNames.CaptureExitAfterCapture] = new( "Close the overlay once a screenshot is delivered." ),
        [LocalNames.CaptureAllowPortalFallback] = new( "If direct capture fails, the desktop can ask to share an image that stays on this computer." ),
        [LocalNames.CaptureRememberRecordingScreen] = new( "Record the screen chosen last time instead of asking each time." ),
        [LocalNames.CaptureOcrLanguages] = new( "Tesseract languages for Copy text from screen, such as eng or eng+deu.", Label: "Text languages" ),
        [LocalNames.PdfPageSize] = new( "Screen keeps today's page size; A4, Letter and Custom use a paper size.", Label: "Page size" ),
        [LocalNames.PdfOrientation] = new( "Auto follows the source; Portrait and Landscape turn the paper, leaving the drawing upright." ),
        [LocalNames.PdfFit] = new( "Viewport keeps 1:1 size; Fit viewport to page fits the screen; Fit content to page fits padded drawing bounds." ),
        [LocalNames.PdfCustomWidth] = new( $"Paper width for Custom, {SettingRangeText.Of( LocalNames.PdfCustomWidth )} points.", "pt", "Custom width" ),
        [LocalNames.PdfCustomHeight] = new( $"Paper height for Custom, {SettingRangeText.Of( LocalNames.PdfCustomHeight )} points.", "pt", "Custom height" ),
        [LocalNames.PdfPageMargin] =
            new( $"Blank margin inside each paper edge, {SettingRangeText.Of( LocalNames.PdfPageMargin )} points. A margin that fills the page refuses export.",
                "pt" ),
        [LocalNames.PdfImportDpi] =
            new( $"How finely Import PDF renders a page, {SettingRangeText.Of( LocalNames.PdfImportDpi )} dots per inch. Pages stay under 2400 pixels.",
                Label: "Import density" ),
        [LocalNames.PdfContentSourcePadding] =
            new( $"Space around drawings before Fit content to page scales them, {SettingRangeText.Of( LocalNames.PdfContentSourcePadding )} scene units.",
                "px", "Content padding" ),
        [LocalNames.PdfLabels] = new( "Add a one-line label over each finished page, including redacted pages.", Label: "Show labels" ),
        [LocalNames.PdfLabelPosition] = new( "Place the label in a header or footer corner, or at the bottom centre." ),
        [LocalNames.PdfLabelContent] = new( "Board and page names, document page number, or the custom template below." ),
        [LocalNames.PdfLabelTemplate] =
            new( $"Label with placeholders {string.Join( ", ", PdfLabelTemplate.Placeholders )}. {{{{ and }}}} are braces." ),
        [LocalNames.PdfLabelFontSize] =
            new( $"Sans label size, {SettingRangeText.Of( LocalNames.PdfLabelFontSize )} points; long labels are shortened to one line.", "pt" ),
        [LocalNames.PdfLabelMargin] =
            new( $"Distance of labels from paper edges, {SettingRangeText.Of( LocalNames.PdfLabelMargin )} points; tiny pages omit labels.", "pt" ),
        [LocalNames.DaemonEnabled] = new( "Allow Wayscriber to wait in the background." ),
        [LocalNames.DaemonTray] = new( "Show the system tray icon in daemon mode. Requires a tray host and a daemon restart.", null, "System tray icon" ),
        [LocalNames.DaemonAllowRemoteControl] = new( "Let scripts and agents run commands on Linux.", Label: "Allow scripts and agents to control Wayscriber" ),
        [LocalNames.DaemonShowQuestionMarkNumbers] = new( "Number marks on the question canvas. The saved image shows the numbers assigned to marks." ),
        [Wayscriber.Config.ToggleShortcut.Path] = new(
            "GTK accelerator preference, for example <Super>g; blank uses <Ctrl><Shift>g. Read shortcut shows the desktop binding.",
            Label: "Show or hide overlay" ),
        [LocalNames.DaemonActivationSignal] = new( "Signal that shows or hides the overlay." ),
        [LocalNames.DaemonActivationDebounceMs] = new( "Repeated signals within this time are ignored.", "ms", "Activation debounce" ),
        [LocalNames.DaemonUpdateCheck] =
            new( "Check the release feed, with a source repository fallback, while the daemon runs. Off by default.", null, "Check for updates automatically" ),
        [LocalNames.DaemonUpdateNotify] =
            new( "Show a desktop notification once for each newer release an automatic check finds. The tray lists it either way.", null,
                "Notify about updates" ),
        [LocalNames.DaemonUpdateCheckHours] =
            new( $"Hours between automatic update checks, {SettingRangeText.Of( LocalNames.DaemonUpdateCheckHours )}.", "h", "Update check interval" ),
        [LocalNames.DaemonUpdateFeedUrl] = new( "HTTPS feed URL without credentials or query strings. Empty uses GitHub releases.", null, "Release feed URL" ),
        [LocalNames.DaemonUpdateIncludePreReleases] = new( "Allow pre-releases supplied by the feed. GitHub latest returns stable releases only.", null,
            "Include pre-releases" ),
        [LocalNames.PerformancePreferFractionalScaling] = new( "Render at the output's exact scale when supported." ),
        [LocalNames.PerformanceBufferCount] = new( $"Frame buffers the overlay cycles through, {SettingRangeText.Of( LocalNames.PerformanceBufferCount )}." ),
        [LocalNames.PerformanceUseFrameCallbacks] = new( "Pace drawing to the compositor's frame callbacks." ),
        [LocalNames.PerformanceLockShmPages] = new( "Keep shared-memory frame buffers in RAM.", Label: "Lock shared-memory pages" ),
        [LocalNames.PerformanceEnableAntialiasing] = new( "Smooth the edges of strokes and shapes." ),
        [LocalNames.SessionSave] = new( "Save drawings so they survive a restart." ),
        [LocalNames.SessionRestoreOnStart] = new( "Reopen the last session when Wayscriber starts. When off, start a new dated session; the old one stays." ),
        [LocalNames.SessionAutosaveSeconds] = new( "Longest wait before unsaved work is saved. 0 turns it off.", "s", "Autosave" ),
        [LocalNames.SessionPath] = new( "Session file to use. Empty uses the default.", Label: "Session file" ),
        [LocalNames.SessionAutosaveIdleMs] = new( "How long editing must pause before unsaved work is saved.", "ms", "Autosave idle" ),
        [LocalNames.SessionAutosaveFailureBackoffMs] = new( "First wait after a failed save. Each later wait doubles.", "ms", "Retry after failure" ),
        [LocalNames.SessionPersistHistory] = new( "Write each page's undo and redo steps, so history survives a restart.", Label: "Save undo history" ),
        [SessionLimitNames.UndoPath] =
            new( "Keep the newest undo and redo steps per page on disk, bounded by the runtime undo limit.", Label: "Saved undo depth" ),
        [SessionLimitNames.ShapesPath] = new( "Refuse additions beyond this limit. This limit never removes saved shapes, groups or history.",
            Label: "Maximum shapes per page" ),
        [LocalNames.SessionRestoreToolState] = new( "Use a saved session's pen, colours and tool choices when it opens. Off, startup uses the configured " +
                                                    "defaults and switching sessions keeps the tools in use.", Label: "Restore tools" ),
        [LocalNames.SessionBackupRetention] = new( "Rotated .bak copies a save keeps: 1 keeps the file it replaces, 0 writes none.", Label: "Backups" ),
        [LocalNames.SessionCompress] = new( "Gzip session files never, above the threshold, or always.", Label: "Compression" ),
        [LocalNames.SessionAutoCompressThresholdKb] = new( "The size a session file must pass before Auto compresses it.", "KiB", "Compression threshold" ),
        [LocalNames.SessionMaxFileSizeMb] = new( "The largest session file a save writes; a larger save is refused and the saved file stays as it was.",
            "MiB", "Max file size" ),
        [LocalNames.BoardsMaxCount] =
            new( $"The most boards a session holds, {SettingRangeText.Of( LocalNames.BoardsMaxCount )}. " +
                "New and restored boards beyond it are refused.", Label: "Most boards" ),
        [LocalNames.BoardsPeekDelayMs] =
            new( "How long Peek at boards (F3) is held before the strip of pages slides in, " +
                $"{SettingRangeText.Of( LocalNames.BoardsPeekDelayMs )} ms; 0 is at once. " +
                "With a short delay, a slow tap can show a bit of the strip.", "ms", "Board peek delay" ),
        [LocalNames.BoardsStart] = new( "The board a new session opens on, before Default mode under Overlay; --mode chooses one for a single launch.",
            Label: "Start board" ),
        [LocalNames.BoardsAutoCreate] = new( "A slot key past the last board makes whiteboards up to that slot and opens it. Off, it says there is none.",
            Label: "Make boards for empty slots" ),
        [LocalNames.BoardsPanEnabled] = new( "Space+drag moves a board's page. Off, board pages show from their start, and where they were moved is kept.",
            Label: "Move boards with Space+drag" ),
        [LocalNames.BoardsShowPanBadge] = new( "Show Moved in the status bar once a board is moved; click it to put the board back.", Label: "Show Moved" ),
        [LocalNames.LoggingMinimumLevel] = new( "Least severe messages to record." ),
        [LocalNames.LoggingFileEnabled] = new( "Also write the log to a file.", Label: "Log to file" )
    };

}
