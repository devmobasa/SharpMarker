namespace SharpMarker.Interaction.Localization;

/// <summary>Notices from operations, history playback, shortcuts and worker results.</summary>
public abstract partial class RuntimeNoticesText
{
    public abstract string OperationFailed { get; }

    public abstract string BackgroundDecodeFailed { get; }

    public abstract string ScreenFrozen { get; }

    /// <summary>Freeze this monitor froze the toolbar's monitor alone; the others stay live.</summary>
    public abstract string MonitorFrozen { get; }

    public abstract string TextCopied { get; }

    public abstract string ChooseAnImage { get; }

    public abstract string Cut { get; }

    public abstract string ShapesCopied { get; }

    public abstract string CopiedInsideOnly { get; }

    public abstract string TheClipboardCouldNotBeUsed { get; }

    public abstract string PasteCanceledBecauseThePageChanged { get; }

    public abstract string DesktopCaptureDisabledUseBlackOut { get; }

    public abstract string DesktopFreezeTimedOutTryAgain { get; }

    public abstract string AddingImage { get; }

    public abstract string ImageInsertionCanceledOrTimedOut { get; }

    public abstract string RegionCaptureNeedsExactCapture { get; }

    public abstract string FreezeScreenRequiresAVerifiedCaptureOfThisOutput { get; }

    public abstract string ScreenColorPickingIsUnavailable { get; }

    public abstract string ClipboardHoldsNoColour { get; }

    public abstract string TheSelectionIsLocked { get; }

    public abstract string SelectAnObjectFirst { get; }

    public abstract string SelectAtLeastTwoObjects { get; }

    public abstract string TheSelectionIsAlreadyGrouped { get; }

    public abstract string NoDrawingsToClear { get; }

    public abstract string ImageLimitReached { get; }

    public abstract string ImageStorageBudgetFull { get; }

    public abstract string NoDrawingsToClearThePageImageStays { get; }

    public abstract string NothingToUndo { get; }

    public abstract string TheLastPageCannotBeDeleted { get; }

    public abstract string NoDeletedPage { get; }

    public abstract string NoChange { get; }

    public abstract string SelectionCannotChangeInCurrentState { get; }

    public abstract string ImageReloaded { get; }

    public abstract string PageImageReloaded { get; }

    public abstract string SelectOneImageToCrop { get; }

    public abstract string TheImageIsLocked { get; }

    public abstract string ImageUnavailableRetryOrRemoveIt { get; }

    public abstract string ResetCrop { get; }

    public abstract string Crop { get; }

    public abstract string ChangeExceedsEditingLimits { get; }

    public abstract string ColorCopied { get; }

    public abstract string NothingToReplayTheStepsOnlyChangedTheBackground { get; }

    public abstract string UnfinishedRecordingFound { get; }

    public abstract string ReplayStartMarked { get; }

    public abstract string ReplayEndMarked { get; }

    public abstract string ReplayMarksCleared { get; }

    public abstract string ACutNeedsTwoSteps { get; }

    public abstract string PlaybackStopped { get; }

    public abstract string UndoAllFinished { get; }

    public abstract string RedoAllFinished { get; }

    public abstract string StepUndoFinished { get; }

    public abstract string StepRedoFinished { get; }

    public abstract string Redaction { get; }

    public abstract string DesktopCaptureDisabledUseSecure { get; }

    public abstract string RedactionQueuedWhileTheDesktopFreezes { get; }

    public abstract string FreezingDesktopForRedaction { get; }

    public abstract string RedactionAddedAsSecure { get; }

    public abstract string RedactionCanceledBecauseItsTargetChanged { get; }

    public abstract string DesktopFrozenForBlur { get; }

    public abstract string DesktopFreezeFailedRedactionAddedAsSecure { get; }

    public abstract string RegionReviewNeedsDirectCaptureOfThisOutput { get; }

    public abstract string Measure { get; }

    public abstract string ScreenCaptureForTextRecognitionFailed { get; }

    public abstract string ExactCaptureFailed { get; }

    public abstract string TheOpenedSessionWasInvalid { get; }

    public abstract string EscapeClosesPanelsAndCannotBeAShortcut { get; }

    public abstract string ThatKeyCannotBeAShortcut { get; }

    public abstract string NoTextFound { get; }

    public abstract string TextRecognitionTimedOut { get; }
}
