namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishCaptureText : CaptureText
{
    public override System.Collections.Immutable.ImmutableArray<string> ExportButtons { get; }

    public override System.Collections.Immutable.ImmutableArray<string> RegionButtons { get; }

    public EnglishCaptureText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        PortalPurpose = transform( "Your desktop will ask to share the screen so Wayscriber can use it for capture or drawing tools on this device." );
        PortalColorPurpose = transform( "Your desktop will ask you to pick a colour for the drawing tools in Wayscriber." );
        PortalRecordingPurpose = transform( "Your desktop will ask to share a screen so Wayscriber can record it." );
        TextLegend = transform( "Drag over text to copy it · click a window · Ctrl+A whole screen · Esc cancels" );
        ImageLegend = transform( "Drag a region or click a window to add it as an image · Esc cancels" );
        RegionLegend = transform( "Drag a region or click a window · Ctrl+A whole screen · Esc cancels" );
        RegionWindowsLegend = transform( "Drag a region or click a window · Ctrl+A whole screen · Space windows · Esc cancels" );
        TextWindowsLegend = transform( "Drag over text or click a window · Ctrl+A whole screen · Space windows · Esc cancels" );
        ImageWindowsLegend = transform( "Drag a region or click a window to add it as an image · Space windows · Esc cancels" );
        WindowLegend = transform( "Click a window · Super+arrows choose · Enter picks · Space region · Esc cancels" );
        DrawingsUnavailable = transform( "Drawings are unavailable; raw capture is still available" );
        ImageNotAdded = transform( "Image was not added; retry Board or choose another destination" );
        RegionHint = transform( "Ctrl+C Copy · Ctrl+S Save · Enter Both · B Board · X Cut · D Drawings · Ctrl+arrows trim · Esc Cancel" );
        _cutPreviewFailed = transform( "Cut preview failed; Undo or Reset to recover. {0}" );
        _pxOf = transform( "{0} × {1} px of {2} × {3} · {4}" );
        CloseTheRegionPickerFirst = transform( "Close the region picker first" );
        FreezingTheScreen = transform( "Freezing the screen…" );
        EnterCtrlCCopyCtrlSSaveRReset = transform( "Enter/Ctrl+C: Copy · Ctrl+S: Save · R: Reset · Esc: Close" );
        CloseReviewFirst = transform( "Close review first" );
        CutPreviewTimedOut = transform( "Cut preview timed out; Undo or Reset to recover" );
        TimedOutRetryCopyOrSave = transform( "Timed out; retry Copy or Save" );
        CancellationRequestedAwaitingDeliveryOutcome = transform( "Cancellation requested; awaiting delivery outcome…" );
        DeliveringEscapeRequestsCancellation = transform( "Delivering… Escape requests cancellation" );
        UpdatingCutPreview = transform( "Updating cut preview…" );
        CutModeHint = transform( "Drag to cut rows or columns · Ctrl+Z Undo · Ctrl+Y Redo · Esc leaves Cut" );
        XCutCtrlZUndoCtrlYRedoR = transform( "X Cut · Ctrl+Z Undo · Ctrl+Y Redo · R Reset · Esc Cancel" );
        ThatCutWouldRemoveTheEntireRemainingImage = transform( "That cut would remove the entire remaining image." );
        Reset = transform( "Reset" );
        RecentScreenshotFormat = transform( "{0} · {1:yyyy-MM-dd HH:mm:ss}" );
        RecentScreenshots = transform( "Recent screenshots" );
        ShowScreenshotInFolder = transform( "Show in folder" );
        RecentScreenshotMissing = transform( "This screenshot is no longer available." );
        RecentScreenshotCopyFailed = transform( "Could not copy this screenshot." );
        Copy = transform( "Copy" );
        Save = transform( "Save" );
        Close = transform( "Close" );
        Both = transform( "Both" );
        Board = transform( "Board" );
        Cancel = transform( "Cancel" );
        Cut = transform( "Cut" );
        Undo = transform( "Undo" );
        Redo = transform( "Redo" );
        IncludeDrawings = transform( "Include drawings" );
        AddingImageEscapeRequestsCancellation = transform( "Adding image… Escape requests cancellation" );
        ProblemReportTitle = transform( "Report a problem" );
        ProblemReportSavedFormat = transform( "Saved image, marks, summary, diagnostics. {0}" );
        ProblemReportSaveFailed = transform( "Could not save the problem report" );
        ProblemReportDiagnosticMissing = transform( "No information was available." );
        ProblemReportReadingGuide = transform( "Open image.png first. Use the numbered marks and the diagnostic files to describe what happened." );
        HiddenText = transform( "[redacted]" );
        BundleReadingGuide = transform( "Open image.png first. Answer by mark number." );
        AddMarkNote = transform( "Add note…" );
        MakeMarkFirst = transform( "Make this 1" );
        MarkNumber = transform( "Number" );
        MarkNumberNeedsSelection = transform( "Select a mark on the question canvas first." );
        RemoveMarkNumber = transform( "Remove number" );
        NumberThisMark = transform( "Number this mark" );
        MarkNeedsNumber = transform( "Choose Number this mark to restore its number." );
        MarkAlreadyNumbered = transform( "This mark already has a number." );
        UnnumberedMarksHeading = transform( "Not numbered" );
        MarkNoteAction = transform( "Edit mark note" );
        MarkNotePlaceholder = transform( "Mark note" );
        MarkNoteHint = transform( "Enter saves the mark note · Esc cancels · Clear the field to remove it" );
        MarkNoteNeedsMark = transform( "Draw or select a mark on a screen question first." );
        _markNoteLength = transform( "Keep the mark note to {0} characters." );
        QuestionCaption = transform( "Screen question" );
        QuestionCaptureUnavailable = transform( "Screen capture is unavailable." );
        QuestionMarkNow = transform( "Mark now" );
        QuestionChooseDisplay = transform( "Select Mark now to use this display." );
        _questionTimeLeft = transform( "{0}s left" );
        QuestionFinishFirst = transform( "Finish the screen question first." );
        QuestionInstructions = transform( "Finish text, notes, or polygons. Enter sends. Esc cancels." );
        QuestionBadgeTooltip = transform( "Click for note, order and number" );
        QuestionBadgeAndKeyHint = transform( "Click a number to add a note or change its order. {0} adds a note." );
        QuestionBadgeOnlyHint = transform( "Click a number to add a note or change its order." );
        QuestionSelectedMarkKeyHint = transform( "Select a mark and press {0} to add a note." );
        QuestionSelectedMarkPaletteHint = transform( "Select a mark and choose Add or edit mark note… in the command palette." );
        QuestionOriginalPixels = transform( "Send includes original pixels under all marks." );
        QuestionNeedsSpace = transform( "The display is too small to show the question card." );
        QuestionRegionLegend = transform( "Drag a region · Ctrl+A whole screen · Esc cancels" );
        QuestionSend = transform( "Send" );
        QuestionWindowLegend = transform( "Click a window · Super+arrows choose · Enter picks · Esc cancels" );
        ExportButtons = [Reset, Copy, Save, Close];
        RegionButtons = [Copy, Save, Both, Board, Cancel, Cut, Undo, Redo, Reset, IncludeDrawings];
    }

    public override string CloseTheRegionPickerFirst { get; }

    public override string FreezingTheScreen { get; }

    public override string EnterCtrlCCopyCtrlSSaveRReset { get; }

    public override string CloseReviewFirst { get; }

    public override string CutPreviewTimedOut { get; }

    public override string TimedOutRetryCopyOrSave { get; }

    public override string CancellationRequestedAwaitingDeliveryOutcome { get; }

    public override string DeliveringEscapeRequestsCancellation { get; }

    public override string UpdatingCutPreview { get; }

    public override string CutModeHint { get; }

    public override string XCutCtrlZUndoCtrlYRedoR { get; }

    public override string ThatCutWouldRemoveTheEntireRemainingImage { get; }

    public override string Reset { get; }

    public override string RecentScreenshots { get; }

    protected override string RecentScreenshotFormat { get; }

    public override string ShowScreenshotInFolder { get; }

    public override string RecentScreenshotMissing { get; }

    public override string RecentScreenshotCopyFailed { get; }

    public override string Copy { get; }

    public override string Save { get; }

    public override string Close { get; }

    public override string Both { get; }

    public override string Board { get; }

    public override string Cancel { get; }

    public override string Cut { get; }

    public override string Undo { get; }

    public override string Redo { get; }

    public override string IncludeDrawings { get; }

    public override string AddingImageEscapeRequestsCancellation { get; }

    public override string ProblemReportTitle { get; }

    protected override string ProblemReportSavedFormat { get; }

    public override string ProblemReportSaveFailed { get; }

    public override string ProblemReportDiagnosticMissing { get; }

    public override string ProblemReportReadingGuide { get; }

    public override string HiddenText { get; }

    public override string BundleReadingGuide { get; }

    public override string AddMarkNote { get; }

    public override string MakeMarkFirst { get; }

    public override string MarkNumber { get; }

    public override string MarkNumberNeedsSelection { get; }

    public override string RemoveMarkNumber { get; }

    public override string NumberThisMark { get; }

    public override string MarkNeedsNumber { get; }

    public override string MarkAlreadyNumbered { get; }

    public override string UnnumberedMarksHeading { get; }

    public override string MarkNoteAction { get; }

    public override string MarkNotePlaceholder { get; }

    public override string MarkNoteHint { get; }

    public override string MarkNoteNeedsMark { get; }

    private readonly string _markNoteLength;

    public override string MarkNoteLengthLimit( int maximum ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _markNoteLength, maximum );

    public override string QuestionCaption { get; }

    public override string QuestionCaptureUnavailable { get; }

    public override string QuestionMarkNow { get; }

    public override string QuestionChooseDisplay { get; }

    private readonly string _questionTimeLeft;

    public override string QuestionTimeLeft( int seconds ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _questionTimeLeft, seconds );

    public override string QuestionFinishFirst { get; }

    public override string QuestionInstructions { get; }

    public override string QuestionBadgeTooltip { get; }

    protected override string QuestionBadgeAndKeyHint { get; }

    protected override string QuestionBadgeOnlyHint { get; }

    protected override string QuestionSelectedMarkKeyHint { get; }

    protected override string QuestionSelectedMarkPaletteHint { get; }

    public override string QuestionOriginalPixels { get; }

    public override string QuestionNeedsSpace { get; }

    public override string QuestionRegionLegend { get; }

    public override string QuestionSend { get; }

    public override string QuestionWindowLegend { get; }
}
