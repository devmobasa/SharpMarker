namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishRuntimeNoticesText : RuntimeNoticesText
{
    public EnglishRuntimeNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _pastedOne = transform( "Pasted {0} object" );
        _pastedMany = transform( "Pasted {0} objects" );
        _copiedOne = transform( "Copied {0} character{1}" );
        _copiedMany = transform( "Copied {0} characters{1}" );
        _unreadable = transform( " · some were unreadable" );
        _removedKeys = transform( " (removed {0})" );
        _previousKeys = transform( " (was {0})" );
        NoShortcut = transform( "no shortcut" );
        _undoProgress = transform( "Undoing {0} of {1} · any key stops" );
        _redoProgress = transform( "Redoing {0} of {1} · any key stops" );
        MeasureOutputChanged = transform( "Measure closed: the output changed" );
        OperationFailed = transform( "Operation failed; the drawing was retained" );
        BackgroundDecodeFailed = transform( "Image background could not be decoded" );
        ScreenFrozen = transform( "Screen frozen" );
        MonitorFrozen = transform( "This monitor frozen · the others stay live" );
        TextCopied = transform( "Text copied" );
        _picked = transform( "Picked {0}" );
        _skippedLockedObjectS = transform( "Skipped {0} locked object(s)." );
        _paletteSize = transform( "Palette size {0}%" );
        _toolbarSize = transform( "Toolbar size {0}%" );
        _pageLimitOfReached = transform( "Page limit of {0} reached" );
        _shapesPerPageLimitReached = transform( "Shape limit of {0} per page reached; remove drawings or raise Maximum shapes per page in Settings." );
        _boardLimitOfReached = transform( "Board limit of {0} reached" );
        _imported = transform( "Imported {0}" );
        _importedPdf = transform( "{0}: {1} pages imported" );
        _importedPdfPartly = transform( "{0}: {1} pages imported, {2} left out" );
        _isAlreadyItsShortcut = transform( "{0} is already its shortcut" );
        _alreadyRuns = transform( "{0} already runs {1}" );
        _hasNoShortcutNow = transform( "{0} has no shortcut now" );
        _nowRunsOn = transform( "{0} now runs on {1}" );
        _hasNoShortcut = transform( "{0} has no shortcut" );
        _shortcutClearedWithPrevious = transform( "{0} has no shortcut now{1}" );
        _notResetCannotBeItsShortcut = transform( "Not reset: {0} cannot be its shortcut" );
        _notResetConfigurationAlsoGives = transform( "Not reset: the configuration gives {0} to {1} too" );
        _notResetRunsNow = transform( "Not reset: {0} runs {1} now" );
        _alreadyHasItsDefaultShortcut = transform( "{0} already has its default shortcut" );
        _isBackTo = transform( "{0} is back to {1}{2}" );
        _runsNow = transform( "; {0} runs {1} now" );
        _notChangedWouldBeRemovedFrom = transform( "Not changed: {0} would be removed from {1}" );
        _notChangedWouldBeAddedTo = transform( "Not changed: {0} would be added to {1}" );
        ChooseAnImage = transform( "Choose an image…" );
        Cut = transform( "Cut" );
        ShapesCopied = transform( "Shapes copied" );
        CopiedInsideOnly = transform( "Copied inside Wayscriber only; the system clipboard is unavailable" );
        TheClipboardCouldNotBeUsed = transform( "The clipboard could not be used" );
        PasteCanceledBecauseThePageChanged = transform( "Paste canceled because the page changed" );
        DesktopCaptureDisabledUseBlackOut = transform( "Desktop capture is disabled; use Black out or a board background" );
        DesktopFreezeTimedOutTryAgain = transform( "Desktop freeze timed out; try again" );
        AddingImage = transform( "Adding image…" );
        ImageInsertionCanceledOrTimedOut = transform( "Image insertion canceled or timed out" );
        RegionCaptureNeedsExactCapture = transform( "Capturing a region needs an exact capture of this output" );
        FreezeScreenRequiresAVerifiedCaptureOfThisOutput = transform( "Freeze screen requires a verified capture of this output; the screen stays live" );
        ScreenColorPickingIsUnavailable = transform( "Screen colour picking is unavailable" );
        ClipboardHoldsNoColour = transform( "The clipboard holds no colour; copy one like #3584E4" );
        TheSelectionIsLocked = transform( "The selection is locked" );
        SelectAnObjectFirst = transform( "Select an object first" );
        SelectAtLeastTwoObjects = transform( "Select at least two objects" );
        TheSelectionIsAlreadyGrouped = transform( "The selection is already grouped" );
        NoDrawingsToClear = transform( "No drawings to clear" );
        ImageLimitReached = transform( "Image limit reached" );
        ImageStorageBudgetFull = transform( "Image storage budget is full; delete unneeded pages or start a new session" );
        NoDrawingsToClearThePageImageStays = transform( "No drawings to clear; the page image stays" );
        NothingToUndo = transform( "Nothing to undo" );
        TheLastPageCannotBeDeleted = transform( "The last page cannot be deleted" );
        NoDeletedPage = transform( "No deleted page" );
        NoChange = transform( "No change" );
        SelectionCannotChangeInCurrentState = transform( "The selected objects cannot be changed in their current state." );
        ImageReloaded = transform( "Image reloaded" );
        PageImageReloaded = transform( "Page image reloaded" );
        SelectOneImageToCrop = transform( "Select one image to crop" );
        TheImageIsLocked = transform( "The image is locked" );
        ImageUnavailableRetryOrRemoveIt = transform( "Image unavailable — retry or remove it" );
        ResetCrop = transform( "Reset crop" );
        Crop = transform( "Crop" );
        ChangeExceedsEditingLimits = transform( "The change exceeds the document's editing limits" );
        ColorCopied = transform( "Colour copied" );
        NothingToReplayTheStepsOnlyChangedTheBackground = transform( "Nothing to replay: the steps only changed the background" );
        UnfinishedRecordingFound = transform( "An unfinished recording was found: use Recover recording or Discard recording" );
        ReplayStartMarked = transform( "Replay start marked" );
        ReplayEndMarked = transform( "Replay end marked" );
        ReplayMarksCleared = transform( "Replay marks cleared" );
        ACutNeedsTwoSteps = transform( "A cut needs to span at least two steps" );
        PlaybackStopped = transform( "Playback stopped" );
        UndoAllFinished = transform( "Undo all finished" );
        RedoAllFinished = transform( "Redo all finished" );
        StepUndoFinished = transform( "Step undo finished" );
        StepRedoFinished = transform( "Step redo finished" );
        Redaction = transform( "Redaction" );
        DesktopCaptureDisabledUseSecure = transform( "Desktop capture is disabled; use Secure, Black out or a board background" );
        RedactionQueuedWhileTheDesktopFreezes = transform( "Redaction queued while the desktop freezes…" );
        FreezingDesktopForRedaction = transform( "Freezing desktop for redaction…" );
        RedactionAddedAsSecure = transform( "Redaction added as Secure" );
        RedactionCanceledBecauseItsTargetChanged = transform( "Redaction canceled because its target changed" );
        DesktopFrozenForBlur = transform( "Desktop frozen for the blur · Go live or Ctrl+Shift+T returns to the live screen" );
        DesktopFreezeFailedRedactionAddedAsSecure = transform( "Desktop freeze failed; redaction added as Secure" );
        RegionReviewNeedsDirectCaptureOfThisOutput = transform( "Region review needs direct capture of this output" );
        Measure = transform( "Measure" );
        ScreenCaptureForTextRecognitionFailed = transform( "Screen capture for text recognition failed" );
        ExactCaptureFailed = transform( "The screen could not be captured exactly" );
        TheOpenedSessionWasInvalid = transform( "The opened session was invalid" );
        EscapeClosesPanelsAndCannotBeAShortcut = transform( "Escape closes panels and cannot be a shortcut" );
        ThatKeyCannotBeAShortcut = transform( "That key cannot be a shortcut" );
        NoTextFound = transform( "No text found" );
        TextRecognitionTimedOut = transform( "Text recognition timed out" );
    }

    public override string OperationFailed { get; }

    public override string BackgroundDecodeFailed { get; }

    public override string ScreenFrozen { get; }

    public override string MonitorFrozen { get; }

    public override string TextCopied { get; }

    public override string ChooseAnImage { get; }

    public override string Cut { get; }

    public override string ShapesCopied { get; }

    public override string CopiedInsideOnly { get; }

    public override string TheClipboardCouldNotBeUsed { get; }

    public override string PasteCanceledBecauseThePageChanged { get; }

    public override string DesktopCaptureDisabledUseBlackOut { get; }

    public override string DesktopFreezeTimedOutTryAgain { get; }

    public override string AddingImage { get; }

    public override string ImageInsertionCanceledOrTimedOut { get; }

    public override string RegionCaptureNeedsExactCapture { get; }

    public override string FreezeScreenRequiresAVerifiedCaptureOfThisOutput { get; }

    public override string ScreenColorPickingIsUnavailable { get; }

    public override string ClipboardHoldsNoColour { get; }

    public override string TheSelectionIsLocked { get; }

    public override string SelectAnObjectFirst { get; }

    public override string SelectAtLeastTwoObjects { get; }

    public override string TheSelectionIsAlreadyGrouped { get; }

    public override string NoDrawingsToClear { get; }

    public override string ImageLimitReached { get; }

    public override string ImageStorageBudgetFull { get; }

    public override string NoDrawingsToClearThePageImageStays { get; }

    public override string NothingToUndo { get; }

    public override string TheLastPageCannotBeDeleted { get; }

    public override string NoDeletedPage { get; }

    public override string NoChange { get; }

    public override string SelectionCannotChangeInCurrentState { get; }

    public override string ImageReloaded { get; }

    public override string PageImageReloaded { get; }

    public override string SelectOneImageToCrop { get; }

    public override string TheImageIsLocked { get; }

    public override string ImageUnavailableRetryOrRemoveIt { get; }

    public override string ResetCrop { get; }

    public override string Crop { get; }

    public override string ChangeExceedsEditingLimits { get; }

    public override string ColorCopied { get; }

    public override string NothingToReplayTheStepsOnlyChangedTheBackground { get; }

    public override string UnfinishedRecordingFound { get; }

    public override string ReplayStartMarked { get; }

    public override string ReplayEndMarked { get; }

    public override string ReplayMarksCleared { get; }

    public override string ACutNeedsTwoSteps { get; }

    public override string PlaybackStopped { get; }

    public override string UndoAllFinished { get; }

    public override string RedoAllFinished { get; }

    public override string StepUndoFinished { get; }

    public override string StepRedoFinished { get; }

    public override string Redaction { get; }

    public override string DesktopCaptureDisabledUseSecure { get; }

    public override string RedactionQueuedWhileTheDesktopFreezes { get; }

    public override string FreezingDesktopForRedaction { get; }

    public override string RedactionAddedAsSecure { get; }

    public override string RedactionCanceledBecauseItsTargetChanged { get; }

    public override string DesktopFrozenForBlur { get; }

    public override string DesktopFreezeFailedRedactionAddedAsSecure { get; }

    public override string RegionReviewNeedsDirectCaptureOfThisOutput { get; }

    public override string Measure { get; }

    public override string ScreenCaptureForTextRecognitionFailed { get; }

    public override string ExactCaptureFailed { get; }

    public override string TheOpenedSessionWasInvalid { get; }

    public override string EscapeClosesPanelsAndCannotBeAShortcut { get; }

    public override string ThatKeyCannotBeAShortcut { get; }

    public override string NoTextFound { get; }

    public override string TextRecognitionTimedOut { get; }
}
