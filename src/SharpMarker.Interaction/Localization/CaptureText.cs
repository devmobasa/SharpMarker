namespace SharpMarker.Interaction.Localization;

/// <summary>Capture review and the region picker: buttons, hints and results.</summary>
public abstract partial class CaptureText
{
    public abstract System.Collections.Immutable.ImmutableArray<string> ExportButtons { get; }

    public abstract System.Collections.Immutable.ImmutableArray<string> RegionButtons { get; }

    public abstract string CloseTheRegionPickerFirst { get; }

    public abstract string FreezingTheScreen { get; }

    public abstract string EnterCtrlCCopyCtrlSSaveRReset { get; }

    public abstract string CloseReviewFirst { get; }

    public abstract string CutPreviewTimedOut { get; }

    public abstract string TimedOutRetryCopyOrSave { get; }

    public abstract string CancellationRequestedAwaitingDeliveryOutcome { get; }

    public abstract string DeliveringEscapeRequestsCancellation { get; }

    public abstract string UpdatingCutPreview { get; }

    public abstract string CutModeHint { get; }

    public abstract string XCutCtrlZUndoCtrlYRedoR { get; }

    public abstract string ThatCutWouldRemoveTheEntireRemainingImage { get; }

    public abstract string Reset { get; }

    public abstract string RecentScreenshots { get; }

    public abstract string ShowScreenshotInFolder { get; }

    public abstract string RecentScreenshotMissing { get; }

    public abstract string RecentScreenshotCopyFailed { get; }

    public abstract string Copy { get; }

    public abstract string Save { get; }

    public abstract string Close { get; }

    public abstract string Both { get; }

    public abstract string Board { get; }

    public abstract string Cancel { get; }

    public abstract string Cut { get; }

    public abstract string Undo { get; }

    public abstract string Redo { get; }

    public abstract string IncludeDrawings { get; }

    public abstract string AddingImageEscapeRequestsCancellation { get; }

    public abstract string ProblemReportTitle { get; }

    public abstract string ProblemReportSaveFailed { get; }

    public abstract string ProblemReportDiagnosticMissing { get; }

    public abstract string ProblemReportReadingGuide { get; }

    /// <summary>What a Markdown export or a question's mark list says in place of a text under a Secure or Black-out redaction.</summary>
    public abstract string HiddenText { get; }

    public abstract string BundleReadingGuide { get; }

    public abstract string QuestionCaption { get; }

    public abstract string QuestionCaptureUnavailable { get; }

    public abstract string QuestionMarkNow { get; }

    public abstract string QuestionChooseDisplay { get; }

    public abstract string QuestionTimeLeft( int seconds );

    public abstract string QuestionFinishFirst { get; }

    public abstract string QuestionInstructions { get; }

    public abstract string QuestionBadgeTooltip { get; }

    protected abstract string QuestionBadgeAndKeyHint { get; }

    protected abstract string QuestionBadgeOnlyHint { get; }

    protected abstract string QuestionSelectedMarkKeyHint { get; }

    protected abstract string QuestionSelectedMarkPaletteHint { get; }

    public string QuestionMarkHint( bool showBadges, string? noteKey ) => (showBadges, noteKey) switch
    {
        (true, null ) => QuestionBadgeOnlyHint,
        (true, not null ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, QuestionBadgeAndKeyHint, noteKey ),
        (false, null ) => QuestionSelectedMarkPaletteHint,
        (false, not null ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, QuestionSelectedMarkKeyHint, noteKey )
    };

    public abstract string QuestionOriginalPixels { get; }

    public abstract string QuestionNeedsSpace { get; }

    public abstract string QuestionRegionLegend { get; }

    public abstract string QuestionSend { get; }

    public abstract string AddMarkNote { get; }

    public abstract string MakeMarkFirst { get; }

    public abstract string MarkNumber { get; }

    public abstract string MarkNumberNeedsSelection { get; }

    public abstract string RemoveMarkNumber { get; }

    public abstract string NumberThisMark { get; }

    public abstract string MarkNeedsNumber { get; }

    public abstract string MarkAlreadyNumbered { get; }

    public abstract string UnnumberedMarksHeading { get; }

    public abstract string MarkNoteAction { get; }

    public abstract string MarkNotePlaceholder { get; }

    public abstract string MarkNoteHint { get; }

    public abstract string MarkNoteNeedsMark { get; }

    public abstract string MarkNoteLengthLimit( int maximum );

    public abstract string QuestionWindowLegend { get; }
}
