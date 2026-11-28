using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// The range each numeric setting's box offers: the bounds that Config's normalizing clamps to, from its limit constants, and the step of
/// one click. A number without an entry offers 0 to 10000 in steps of 1.
/// </summary>
internal static class SettingRanges
{
    internal static (decimal Min, decimal Max, decimal Step) Of( string section, string key )
    {
        if ( section == ToolbarLayoutSettings.Section && key == ToolbarNames.Scale )
        {
            return (( decimal ) ToolbarScaleLimits.Minimum, ( decimal ) ToolbarScaleLimits.Maximum, ToolbarNames.ScaleStep);
        }

        if ( section == LocalNames.InputHud && key == SettingNames.FontSize )
        {
            return (InputHudLimits.MinimumFontSize, InputHudLimits.MaximumFontSize, 1);
        }

        if ( section == SettingNames.Session && Session( key ) is { } session )
        {
            return session;
        }

        if ( section == LocalNames.ClickHighlight )
        {
            return key switch
            {
                LocalNames.Radius => (ClickHighlightLimits.MinimumRadius, ClickHighlightLimits.MaximumRadius, 1),
                LocalNames.OutlineThickness => (ClickHighlightLimits.MinimumOutlineThickness, ClickHighlightLimits.MaximumOutlineThickness, 1),
                _ => (ClickHighlightLimits.MinimumDurationMs, ClickHighlightLimits.MaximumDurationMs, 50)
            };
        }

        return Of( key );
    }

    private static (decimal Min, decimal Max, decimal Step) Of( string key ) => key switch
    {
        ArrowSettingNames.HeadLength => (ArrowConfigLimits.MinimumHeadLengthPx, ArrowConfigLimits.MaximumHeadLengthPx, 1),
        ArrowSettingNames.HeadAngle => (ArrowConfigLimits.MinimumHeadAngleDegrees, ArrowConfigLimits.MaximumHeadAngleDegrees, 1),
        LocalNames.FadeMs => (0, InputHudLimits.MaximumFadeMs, 50),
        LocalNames.LaserWidth => (( decimal ) LaserValues.MinimumWidth, ( decimal ) LaserValues.MaximumWidth, 1),
        LocalNames.LaserHoldMs => (0, LaserValues.MaximumHoldMs, 100),
        LocalNames.LaserFadeMs => (0, LaserValues.MaximumFadeMs, 50),
        PaletteNoticeLimits.Key => (PaletteNoticeLimits.Off, PaletteNoticeLimits.MaximumMs, 100),
        MessageLimits.NoticeKey => (MessageLimits.NoticeMinimumMs, MessageLimits.NoticeMaximumMs, 100),
        MessageLimits.ToastKey => (MessageLimits.ToastMinimumMs, MessageLimits.ToastMaximumMs, 100),
        LocalNames.MinimumWidth => (TabletLimits.MinimumWidthPercent, TabletLimits.FullWidthPercent, 1),
        LocalNames.BufferCount => (PerformanceLimits.MinimumBufferCount, PerformanceLimits.MaximumBufferCount, 1),
        LocalNames.AutosaveSeconds => (0, SessionLimits.MaximumAutosaveSeconds, 1),
        LocalNames.ActivationDebounceMs => (0, DaemonLimits.MaximumActivationDebounceMs, 10),
        LocalNames.UpdateCheckHours => (DaemonLimits.MinimumUpdateCheckHours, DaemonLimits.MaximumUpdateCheckHours, 1),
        LocalNames.DisplayMs => (InputHudLimits.MinimumDisplayMs, InputHudLimits.MaximumDisplayMs, 100),
        LocalNames.ReplayStepMs => (ReplayPaceLimits.MinimumMs, ReplayPaceLimits.MaximumMs, 50),
        LocalNames.ReplayHoldFirstSeconds => (0, ReplayLimits.MaximumHoldFirstSeconds, 1),
        LocalNames.ReplayHoldLastSeconds => (0, ReplayLimits.MaximumHoldLastSeconds, 1),
        LocalNames.ReplayLastSteps => (1, ReplayLimits.MaximumLastSteps, 1),
        LocalNames.ReplayLastMinutes => (1, ReplayLimits.MaximumLastMinutes, 1),
        LocalNames.TimerMinutes => (PresenterTimerLimits.MinimumMinutes, PresenterTimerLimits.MaximumMinutes, 1),
        LocalNames.ImportDpi => (PdfImportLimits.MinimumDpi, PdfImportLimits.MaximumDpi, 1),
        LocalNames.CustomUndoSteps or LocalNames.CustomRedoSteps => (DrawingDefaultLimits.MinimumCustomSteps, DrawingDefaultLimits.MaximumCustomSteps, 1),
        LocalNames.HighlighterOpacity => (( decimal ) DrawingDefaultLimits.MinimumHighlighterOpacity,
            ( decimal ) DrawingDefaultLimits.MaximumHighlighterOpacity, .05m),
        LocalNames.PolygonSides => (DrawingDefaultLimits.MinimumPolygonSides, DrawingDefaultLimits.MaximumPolygonSides, 1),
        LocalNames.StampSize => (( decimal ) DrawingDefaultLimits.MinimumStampSize, ( decimal ) DrawingDefaultLimits.MaximumStampSize, 1),
        // Zero has the eraser follow the pen's width; any other width keeps to the thickness bounds.
        LocalNames.EraserSize => (0, ( decimal ) DrawingDefaultLimits.MaximumThickness, .5m),
        LocalNames.FontWeight => (DrawingDefaultLimits.MinimumFontWeight, DrawingDefaultLimits.MaximumFontWeight, 100),
        LocalNames.UndoLimit => (DrawingDefaultLimits.MinimumUndoLimit, DrawingDefaultLimits.MaximumUndoLimit, 10),
        LocalNames.HitTolerance => (( decimal ) DrawingDefaultLimits.MinimumHitTolerance, ( decimal ) DrawingDefaultLimits.MaximumHitTolerance, 1),
        LocalNames.MaxEntries => (InputHudLimits.MinimumMaxEntries, InputHudLimits.MaximumMaxEntries, 1),
        SettingNames.FontSize => (( decimal ) DrawingDefaultLimits.MinimumFontSize, ( decimal ) DrawingDefaultLimits.MaximumFontSize, 1),
        LocalNames.CustomWidth or LocalNames.CustomHeight => (( decimal ) PdfPageLimits.MinimumCustomSize, ( decimal ) PdfPageLimits.MaximumCustomSize, 1),
        LocalNames.PageMargin or LocalNames.LabelMargin => (0, ( decimal ) PdfPageLimits.MaximumMargin, 1),
        LocalNames.ContentSourcePadding => (0, ( decimal ) PdfPageLimits.MaximumContentPadding, 1),
        LocalNames.LabelFontSize => (( decimal ) PdfPageLimits.MinimumLabelFontSize, ( decimal ) PdfPageLimits.MaximumLabelFontSize, 1),
        LocalNames.MinThickness => (( decimal ) DrawingDefaultLimits.MinimumThickness, ( decimal ) DrawingDefaultLimits.MaximumMinThickness, .5m),
        LocalNames.DefaultThickness or LocalNames.MaxThickness =>
            (( decimal ) DrawingDefaultLimits.MinimumThickness, ( decimal ) DrawingDefaultLimits.MaximumThickness, .5m),
        _ => (0, 10000, 1)
    };

    /// <summary>The ranges of Wayscriber's session file settings, which <see cref="SessionConfig.Normalize"/> clamps to.</summary>
    private static (decimal Min, decimal Max, decimal Step)? Session( string key ) => key switch
    {
        LocalNames.AutosaveIdleMs or LocalNames.AutosaveFailureBackoffMs => (SessionLimits.MinimumAutosaveTimingMs,
            SessionLimits.MaximumAutosaveTimingMs, LocalNames.TimingStepMs),
        LocalNames.BackupRetention => (0, SessionLimits.MaximumBackupRetention, 1),
        LocalNames.AutoCompressThresholdKb => (0, SessionLimits.MaximumAutoCompressThresholdKb, LocalNames.ThresholdStepKb),
        LocalNames.MaxFileSizeMb => (SessionLimits.MinimumFileSizeMb, SessionLimits.MaximumFileSizeMb, 1),
        SessionLimitNames.MaxShapesPerPage => (SessionLimits.MinimumMaxShapesPerPage, int.MaxValue, 1),
        SessionLimitNames.MaxPersistedUndoDepth => (DrawingDefaultLimits.MinimumUndoLimit, DrawingDefaultLimits.MaximumUndoLimit, 1),
        _ => null
    };
}

file static class LocalNames
{
    internal const string ClickHighlight = "clickHighlight";

    internal const string Radius = "radius";

    internal const string OutlineThickness = "outlineThickness";

    internal const string FadeMs = "fadeMs";

    internal const string LaserWidth = "laserWidth";

    internal const string LaserHoldMs = "laserHoldMs";

    internal const string LaserFadeMs = "laserFadeMs";

    internal const string InputHud = "inputHud";

    internal const string MinimumWidth = "minimumWidth";

    internal const string ActivationDebounceMs = "activationDebounceMs";

    internal const string UpdateCheckHours = "updateCheckHours";

    internal const string AutosaveSeconds = "autosaveSeconds";

    internal const string BufferCount = "bufferCount";

    internal const string ContentSourcePadding = "contentSourcePadding";

    internal const string CustomHeight = "customHeight";

    internal const string CustomWidth = "customWidth";

    internal const string DefaultThickness = "defaultThickness";

    internal const string DisplayMs = "displayMs";

    internal const string LabelFontSize = "labelFontSize";

    internal const string LabelMargin = "labelMargin";

    internal const string MaxEntries = "maxEntries";

    internal const string MaxThickness = "maxThickness";

    internal const string MinThickness = "minThickness";

    internal const string PageMargin = "pageMargin";

    internal const string ReplayStepMs = "replayStepMs";

    internal const string ReplayHoldFirstSeconds = "replayHoldFirstSeconds";

    internal const string ReplayHoldLastSeconds = "replayHoldLastSeconds";

    internal const string ReplayLastSteps = "replayLastSteps";

    internal const string ReplayLastMinutes = "replayLastMinutes";

    internal const string TimerMinutes = "timerMinutes";

    internal const string ImportDpi = "importDpi";

    internal const string CustomUndoSteps = "customUndoSteps";

    internal const string CustomRedoSteps = "customRedoSteps";

    internal const string HighlighterOpacity = "highlighterOpacity";

    internal const string PolygonSides = "polygonSides";

    internal const string StampSize = "stampSize";

    internal const string EraserSize = "eraserSize";

    internal const string FontWeight = "fontWeight";

    internal const string UndoLimit = "undoLimit";

    internal const string HitTolerance = "hitTolerance";

    internal const string AutosaveIdleMs = "autosaveIdleMs";

    internal const string AutosaveFailureBackoffMs = "autosaveFailureBackoffMs";

    internal const string BackupRetention = "backupRetention";

    internal const string AutoCompressThresholdKb = "autoCompressThresholdKb";

    internal const string MaxFileSizeMb = "maxFileSizeMb";

    internal const int TimingStepMs = 500;

    internal const int ThresholdStepKb = 10;
}
