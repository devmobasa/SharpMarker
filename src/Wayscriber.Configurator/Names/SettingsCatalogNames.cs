using Wayscriber.Config;

namespace Wayscriber.Configurator;

internal static class SettingsCatalogNames
{
    /// <summary>The key of the preferred output within the overlay section; <see cref="OverlayPreferredOutput"/> is its full path.</summary>
    internal const string PreferredOutputKey = "preferredOutput";

    internal const string Tablet = "tablet";

    internal const string TabletEnabled = "tablet.enabled";

    internal const string TabletPressure = "tablet.pressure";

    internal const string TabletAutoEraser = "tablet.autoEraser";

    internal const string TabletMinimumWidth = "tablet.minimumWidth";

    internal const string Boards = global::Wayscriber.Config.ConfiguratorSections.Boards;

    internal const string BoardsAutoCreate = "boards.autoCreate";

    internal const string BoardsMaxCount = "boards.maxCount";

    internal const string BoardsPanEnabled = "boards.panEnabled";

    internal const string BoardsPeekDelayMs = "boards.peekDelayMs";

    internal const string BoardsShowPanBadge = "boards.showPanBadge";

    internal const string BoardsStart = "boards.start";

    internal const string Capture = "capture";

    internal const string CaptureAllowPortalFallback = "capture.allowPortalFallback";

    internal const string CaptureRememberRecordingScreen = "capture.rememberRecordingScreen";

    internal const string CaptureCopyToClipboard = "capture.copyToClipboard";

    internal const string CaptureEnabled = "capture.enabled";

    internal const string CaptureExitAfterCapture = "capture.exitAfterCapture";

    internal const string CaptureFilenameTemplate = "capture.filenameTemplate";

    internal const string CaptureFormat = "capture.format";

    internal const string CaptureIncludeDrawings = "capture.includeDrawings";

    internal const string CaptureOcrLanguages = "capture.ocrLanguages";

    internal const string CapturePdfFilenameTemplate = "capture.pdfFilenameTemplate";

    internal const string CaptureRegionReview = "capture.regionReview";

    internal const string CaptureScreenshotDirectory = "capture.screenshotDirectory";

    internal const string CaptureShowRegionLegend = "capture.showRegionLegend";

    internal const string CaptureShowRegionLoupe = "capture.showRegionLoupe";

    internal const string CaptureShowRegionSizeReadout = "capture.showRegionSizeReadout";

    internal const string Daemon = "daemon";

    internal const string DaemonActivationDebounceMs = "daemon.activationDebounceMs";

    internal const string DaemonActivationSignal = "daemon.activationSignal";

    internal const string DaemonEnabled = "daemon.enabled";

    internal const string DaemonTray = "daemon.tray";

    internal const string DaemonAllowRemoteControl = "daemon.allowRemoteControl";

    internal const string DaemonShowQuestionMarkNumbersKey = "showQuestionMarkNumbers";

    internal const string DaemonShowQuestionMarkNumbers = "daemon.showQuestionMarkNumbers";

    internal const string DaemonUpdateCheck = "daemon.updateCheck";

    internal const string DaemonUpdateCheckHours = "daemon.updateCheckHours";

    internal const string DaemonUpdateFeedUrl = "daemon.updateFeedUrl";

    internal const string DaemonUpdateIncludePreReleases = "daemon.updateIncludePreReleases";

    internal const string DaemonUpdateNotify = "daemon.updateNotify";

    internal const string Drawing = global::Wayscriber.Config.DragSettingNames.Drawing;

    internal const string DrawingCustomRedoSteps = "drawing.customRedoSteps";

    internal const string DrawingCustomUndoSteps = "drawing.customUndoSteps";

    internal const string DrawingDefaultColor = "drawing.defaultColor";

    internal const string DrawingDefaultThickness = "drawing.defaultThickness";

    internal const string DrawingEraserMode = "drawing.eraserMode";

    internal const string DrawingEraserShape = "drawing.eraserShape";

    internal const string DrawingEraserSize = "drawing.eraserSize";

    internal const string DrawingFillShapes = "drawing.fillShapes";

    internal const string DrawingFontCycle = "drawing.fontCycle";

    internal const string DrawingFontFamily = "drawing.fontFamily";

    internal const string DrawingFontItalic = "drawing.fontItalic";

    internal const string DrawingFontSize = "drawing.fontSize";

    internal const string DrawingFontWeight = "drawing.fontWeight";

    internal const string DrawingHighlighterOpacity = "drawing.highlighterOpacity";

    internal const string DrawingHitTolerance = "drawing.hitTolerance";

    internal const string DrawingMaxThickness = "drawing.maxThickness";

    internal const string DrawingMinThickness = "drawing.minThickness";

    internal const string DrawingPolygonSides = "drawing.polygonSides";

    internal const string DrawingStampSize = "drawing.stampSize";

    internal const string DrawingSmartGuides = "drawing.smartGuides";

    internal const string DrawingArrowsAttach = "drawing.arrowsAttach";

    internal const string DrawingRecognitionSensitivity = "drawing.recognitionSensitivity";

    internal const string DrawingRedactionStyle = "drawing.redactionStyle";

    internal const string DrawingReplayStepMs = "drawing.replayStepMs";

    internal const string DrawingReplayHoldFirstSeconds = "drawing.replayHoldFirstSeconds";

    internal const string DrawingReplayHoldLastSeconds = "drawing.replayHoldLastSeconds";

    internal const string DrawingReplaySize = "drawing.replaySize";

    internal const string DrawingReplayLivePage = "drawing.replayLivePage";

    internal const string DrawingReplayPacing = "drawing.replayPacing";

    internal const string DrawingReplayPageTransition = "drawing.replayPageTransition";

    internal const string DrawingReplayAnimateStrokes = "drawing.replayAnimateStrokes";

    internal const string DrawingReplayLastSteps = "drawing.replayLastSteps";

    internal const string DrawingReplayLastMinutes = "drawing.replayLastMinutes";

    internal const string DrawingShapeRecognitionFeedback = "drawing.shapeRecognitionFeedback";

    internal const string DrawingShapeRecognitionPaperSnap = "drawing.shapeRecognitionPaperSnap";

    internal const string DrawingShowShapeSize = "drawing.showShapeSize";

    internal const string DrawingSmoothingPasses = "drawing.smoothingPasses";

    internal const string DrawingStrokeHalo = "drawing.strokeHalo";

    internal const string DrawingTextBackground = "drawing.textBackground";

    internal const string DrawingTextHalo = "drawing.textHalo";

    internal const string DrawingTextHaloColor = "drawing.textHaloColor";

    internal const string DrawingUndoLimit = "drawing.undoLimit";

    internal const string InputHud = "inputHud";

    internal const string ClickHighlight = "clickHighlight";

    internal const string ClickHighlightEnabled = "clickHighlight.enabled";

    internal const string ClickHighlightRadius = "clickHighlight.radius";

    internal const string ClickHighlightOutlineThickness = "clickHighlight.outlineThickness";

    internal const string ClickHighlightDurationMs = "clickHighlight.durationMs";

    internal const string ClickHighlightFillColor = "clickHighlight.fillColor";

    internal const string ClickHighlightOutlineColor = "clickHighlight.outlineColor";

    internal const string ClickHighlightUsePenColor = "clickHighlight.usePenColor";

    internal const string InputHudCombineRepeats = "inputHud.combineRepeats";

    internal const string InputHudDisplayMs = "inputHud.displayMs";

    internal const string InputHudEnabled = "inputHud.enabled";

    internal const string InputHudMaxEntries = "inputHud.maxEntries";

    internal const string InputHudPosition = "inputHud.position";

    internal const string InputHudShowMouse = "inputHud.showMouse";

    internal const string InputHudShowBareModifiers = "inputHud.showBareModifiers";

    internal const string InputHudFadeMs = "inputHud.fadeMs";

    internal const string InputHudFontSize = "inputHud.fontSize";

    internal const string Logging = "logging";

    internal const string LoggingFileEnabled = "logging.fileEnabled";

    internal const string LoggingMinimumLevel = "logging.minimumLevel";

    internal const string Overlay = global::Wayscriber.Config.ConfiguratorSections.Overlay;

    internal const string OverlayAnimatePalette = "overlay.animatePalette";

    internal const string OverlayPaletteLanding = "overlay.paletteLanding";

    internal const string OverlayPaletteScale = "overlay.paletteScale";

    internal const string OverlayPaletteRows = "overlay.paletteRows";

    internal const string OverlayColorProfile = "overlay.colorProfile";

    internal const string OverlayContextMenu = "overlay.contextMenu";

    internal const string OverlayControlsDodge = "overlay.controlsDodge";

    internal const string OverlayCopyFlash = "overlay.copyFlash";

    internal const string OverlayDefaultMode = "overlay.defaultMode";

    internal const string OverlayFloatingBadgeAlways = "overlay.floatingBadgeAlways";

    internal const string OverlayFloatingBadgePosition = "overlay.floatingBadgePosition";

    internal const string OverlayLaserColor = "overlay.laserColor";

    internal const string OverlayLaserFadeMs = "overlay.laserFadeMs";

    internal const string OverlayLaserHoldMs = "overlay.laserHoldMs";

    internal const string OverlayLaserWidth = "overlay.laserWidth";

    internal const string OverlayNoticeMs = MessageLimits.NoticePath;

    internal const string OverlayOnboardingHints = "overlay.onboardingHints";

    internal const string OverlayPaletteNoticeMs = "overlay.paletteNoticeMs";

    internal const string OverlayPreferredOutput = "overlay.preferredOutput";

    internal const string OverlayMultiMonitor = "overlay.multiMonitor";

    internal const string OverlayUseSeveralMonitors = "overlay.useSeveralMonitors";

    internal const string OverlayPagePerMonitor = "overlay.pagePerMonitor";

    internal const string OverlayShowActiveOutput = "overlay.showActiveOutput";

    internal const string OverlayShowActiveOutputAlways = "overlay.showActiveOutputAlways";

    internal const string OverlayShowFloatingBadge = "overlay.showFloatingBadge";

    internal const string OverlayShowStatusBar = "overlay.showStatusBar";

    internal const string OverlayShowZoomPill = "overlay.showZoomPill";

    internal const string Passthrough = "passthrough";

    internal const string PassthroughChip = "passthrough.chip";

    internal const string PassthroughChipPosition = "passthrough.chipPosition";

    internal const string PassthroughDrawTool = "passthrough.drawTool";

    internal const string PassthroughNotice = "passthrough.notice";

    internal const string PassthroughScrollPassthrough = "passthrough.scrollPassthrough";

    internal const string PresenterPrefix = "presenter";

    internal const string TimerPrefix = "timer";

    internal const string OverlayPresenterHideStatusBar = "overlay.presenterHideStatusBar";

    internal const string OverlayPresenterHideToolPreview = "overlay.presenterHideToolPreview";

    internal const string OverlayPresenterHideToolbar = "overlay.presenterHideToolbar";

    internal const string OverlayPresenterToolbarMode = "overlay.presenterToolbarMode";

    internal const string OverlayPresenterCloseHelp = "overlay.presenterCloseHelp";

    internal const string OverlayPresenterClickHighlights = "overlay.presenterClickHighlights";

    internal const string OverlayPresenterInputHud = "overlay.presenterInputHud";

    internal const string OverlayPresenterToolBehavior = "overlay.presenterToolBehavior";

    internal const string OverlayPresenterNotice = "overlay.presenterNotice";

    internal const string OverlayTimerMinutes = "overlay.timerMinutes";

    internal const string OverlayTimerPosition = "overlay.timerPosition";

    internal const string OverlayTimerStartsWithPresenter = "overlay.timerStartsWithPresenter";

    internal const string OverlayToastMs = MessageLimits.ToastPath;

    internal const string UiTheme = "ui.theme";

    internal const string UiReducedMotion = "ui.reducedMotion";

    internal const string Pdf = "pdf";

    internal const string PdfContentSourcePadding = "pdf.contentSourcePadding";

    internal const string PdfCustomHeight = "pdf.customHeight";

    internal const string PdfCustomWidth = "pdf.customWidth";

    internal const string PdfFit = "pdf.fit";

    internal const string PdfLabelContent = "pdf.labelContent";

    internal const string PdfLabelFontSize = "pdf.labelFontSize";

    internal const string PdfLabelMargin = "pdf.labelMargin";

    internal const string PdfLabelPosition = "pdf.labelPosition";

    internal const string PdfLabels = "pdf.labels";

    internal const string PdfLabelTemplate = "pdf.labelTemplate";

    internal const string PdfOrientation = "pdf.orientation";

    internal const string PdfPageMargin = "pdf.pageMargin";

    internal const string PdfImportDpi = "pdf.importDpi";

    internal const string PdfPageSize = "pdf.pageSize";

    internal const string Performance = "performance";

    internal const string PerformanceBufferCount = "performance.bufferCount";

    internal const string PerformanceEnableAntialiasing = "performance.enableAntialiasing";

    internal const string PerformanceLockShmPages = "performance.lockShmPages";

    internal const string PerformancePreferFractionalScaling = "performance.preferFractionalScaling";

    internal const string PerformanceUseFrameCallbacks = "performance.useFrameCallbacks";

    internal const string Presets = global::Wayscriber.Config.ConfiguratorSections.Presets;

    internal const string Session = global::Wayscriber.Config.ConfiguratorSections.Session;

    internal const string SessionAutosaveSeconds = "session.autosaveSeconds";

    internal const string SessionAutosaveIdleMs = "session.autosaveIdleMs";

    internal const string SessionAutosaveFailureBackoffMs = "session.autosaveFailureBackoffMs";

    internal const string SessionPersistHistory = "session.persistHistory";

    internal const string SessionRestoreToolState = "session.restoreToolState";

    internal const string SessionBackupRetention = "session.backupRetention";

    internal const string SessionCompress = "session.compress";

    internal const string SessionAutoCompressThresholdKb = "session.autoCompressThresholdKb";

    internal const string SessionMaxFileSizeMb = "session.maxFileSizeMb";

    internal const string SessionPath = "session.path";

    internal const string SessionRestoreOnStart = "session.restoreOnStart";

    internal const string SessionSave = "session.save";

    internal const string Toolbar = "toolbar";

    internal const string ToolbarDisplay = "toolbar.display";

    internal const string ToolbarEnabled = "toolbar.enabled";

    internal const string ToolbarHiddenItems = "toolbar.hiddenItems";

    internal const string ToolbarStepSection = "toolbar.stepSection";

    internal const string ToolbarStepDelay = "toolbar.stepDelay";

    internal const string ToolbarHistory = "toolbar.history";

    internal const string ToolbarIdleFade = "toolbar.idleFade";

    internal const string ToolbarItemOrder = "toolbar.itemOrder";

    internal const string ToolbarPinned = "toolbar.pinned";

    internal const string ToolbarPositionX = "toolbar.positionX";

    internal const string ToolbarPositionY = "toolbar.positionY";

    internal const string ToolbarPresets = "toolbar.presets";

    internal const string ToolbarQuickColors = "toolbar.quickColors";

    internal const string ToolbarRememberState = "toolbar.rememberState";

    internal const string ToolbarShowAtStart = "toolbar.showAtStart";

    internal const string ToolbarShortcutHints = "toolbar.shortcutHints";

    internal const string ToolbarShowToolPreview = "toolbar.showToolPreview";

    internal const string ToolbarUseIcons = "toolbar.useIcons";

    internal const string ToolbarVisible = "toolbar.visible";
}
