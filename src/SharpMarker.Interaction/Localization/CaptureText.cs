using System.Collections.Immutable;
using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>Capture review and the region picker: buttons, hints and results.</summary>
public sealed partial class CaptureText
{
    public required ImmutableArray<string> ExportButtons { get; init; }

    public required ImmutableArray<string> RegionButtons { get; init; }

    public required string CloseTheRegionPickerFirst { get; init; }

    public required string FreezingTheScreen { get; init; }

    public required string EnterCtrlCCopyCtrlSSaveRReset { get; init; }

    public required string CloseReviewFirst { get; init; }

    public required string CutPreviewTimedOut { get; init; }

    public required string TimedOutRetryCopyOrSave { get; init; }

    public required string CancellationRequestedAwaitingDeliveryOutcome { get; init; }

    public required string DeliveringEscapeRequestsCancellation { get; init; }

    public required string UpdatingCutPreview { get; init; }

    public required string CutModeHint { get; init; }

    public required string XCutCtrlZUndoCtrlYRedoR { get; init; }

    public required string ThatCutWouldRemoveTheEntireRemainingImage { get; init; }

    public required string Reset { get; init; }

    public required string RecentScreenshots { get; init; }

    public required string RecentScreenshotFormat { get; init; }

    public required string ShowScreenshotInFolder { get; init; }

    public required string RecentScreenshotMissing { get; init; }

    public required string RecentScreenshotCopyFailed { get; init; }

    public required string Copy { get; init; }

    public required string Save { get; init; }

    public required string Close { get; init; }

    public required string Both { get; init; }

    public required string Board { get; init; }

    public required string Cancel { get; init; }

    public required string Cut { get; init; }

    public required string Undo { get; init; }

    public required string Redo { get; init; }

    public required string IncludeDrawings { get; init; }

    public required string AddingImageEscapeRequestsCancellation { get; init; }

    public required string ProblemReportTitle { get; init; }

    public required string ProblemReportSavedFormat { get; init; }

    public required string ProblemReportSaveFailed { get; init; }

    public required string ProblemReportDiagnosticMissing { get; init; }

    public required string ProblemReportReadingGuide { get; init; }

    /// <summary>What a Markdown export or a question's mark list says in place of a text under a Secure or Black-out redaction.</summary>
    public required string HiddenText { get; init; }

    public required string BundleReadingGuide { get; init; }

    public required string QuestionCaption { get; init; }

    public required string QuestionCaptureUnavailable { get; init; }

    public required string QuestionMarkNow { get; init; }

    public required string QuestionChooseDisplay { get; init; }

    public required string QuestionTimeLeftFormat { get; init; }

    public required string QuestionFinishFirst { get; init; }

    public required string QuestionInstructions { get; init; }

    public required string QuestionBadgeTooltip { get; init; }

    public required string QuestionBadgeAndKeyHintFormat { get; init; }

    public required string QuestionBadgeOnlyHint { get; init; }

    public required string QuestionSelectedMarkKeyHintFormat { get; init; }

    public required string QuestionSelectedMarkPaletteHint { get; init; }

    public required string QuestionOriginalPixels { get; init; }

    public required string QuestionNeedsSpace { get; init; }

    public required string QuestionRegionLegend { get; init; }

    public required string QuestionSend { get; init; }

    public required string AddMarkNote { get; init; }

    public required string MakeMarkFirst { get; init; }

    public required string MarkNumber { get; init; }

    public required string MarkNumberNeedsSelection { get; init; }

    public required string RemoveMarkNumber { get; init; }

    public required string NumberThisMark { get; init; }

    public required string MarkNeedsNumber { get; init; }

    public required string MarkAlreadyNumbered { get; init; }

    public required string UnnumberedMarksHeading { get; init; }

    public required string MarkNoteAction { get; init; }

    public required string MarkNotePlaceholder { get; init; }

    public required string MarkNoteHint { get; init; }

    public required string MarkNoteNeedsMark { get; init; }

    public required string MarkNoteLengthLimitFormat { get; init; }

    public required string QuestionWindowLegend { get; init; }

    public required string CutPreviewFailedFormat { get; init; }

    public required string PxOfFormat { get; init; }

    public required string PortalPurpose { get; init; }

    public required string PortalColorPurpose { get; init; }

    public required string PortalRecordingPurpose { get; init; }

    public required string TextLegend { get; init; }

    public required string ImageLegend { get; init; }

    public required string RegionLegend { get; init; }

    /// <summary>The region legend while the compositor has listed windows, which Space chooses among by key.</summary>
    public required string RegionWindowsLegend { get; init; }

    public required string TextWindowsLegend { get; init; }

    public required string ImageWindowsLegend { get; init; }

    /// <summary>The legend while Space has the picker choose windows.</summary>
    public required string WindowLegend { get; init; }

    public required string DrawingsUnavailable { get; init; }

    public required string ImageNotAdded { get; init; }

    public required string RegionHint { get; init; }

    public string QuestionMarkHint( bool showBadges, string? noteKey ) => (showBadges, noteKey) switch
    {
        (true, null ) => QuestionBadgeOnlyHint,
        (true, not null ) => string.Format( CultureInfo.InvariantCulture, QuestionBadgeAndKeyHintFormat, noteKey ),
        (false, null ) => QuestionSelectedMarkPaletteHint,
        (false, not null ) => string.Format( CultureInfo.InvariantCulture, QuestionSelectedMarkKeyHintFormat, noteKey )
    };

    public string RecentScreenshotLabel( string name, DateTimeOffset capturedAt ) =>
        string.Format( CultureInfo.InvariantCulture, RecentScreenshotFormat, name, capturedAt.ToLocalTime( ) );

    public string ProblemReportSaved( string folder ) =>
        string.Format( CultureInfo.InvariantCulture, ProblemReportSavedFormat, folder );

    public string CutPreviewFailed( string text ) =>
        string.Format( CultureInfo.InvariantCulture, CutPreviewFailedFormat, text );

    public string PxOf( int width, int height, int originalWidth, int originalHeight, string label ) =>
        string.Format( CultureInfo.InvariantCulture, PxOfFormat, width, height, originalWidth, originalHeight, label );

    public string MarkNoteLengthLimit( int maximum ) =>
        string.Format( CultureInfo.InvariantCulture, MarkNoteLengthLimitFormat, maximum );

    public string QuestionTimeLeft( int seconds ) =>
        string.Format( CultureInfo.InvariantCulture, QuestionTimeLeftFormat, seconds );
}
