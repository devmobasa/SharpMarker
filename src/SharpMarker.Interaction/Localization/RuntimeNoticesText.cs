using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>
/// Notices from operations, history playback, shortcuts and worker results, with one instance for each language. A property whose name ends
/// in <c>Format</c> is a pattern that only the methods of this class fill in.
/// </summary>
public sealed partial class RuntimeNoticesText
{
    /// <summary>An operation failed and changed nothing in the drawing.</summary>
    public required string OperationFailed { get; init; }

    /// <summary>The image behind the page could not be decoded.</summary>
    public required string BackgroundDecodeFailed { get; init; }

    /// <summary>Freeze screen froze the screen.</summary>
    public required string ScreenFrozen { get; init; }

    /// <summary>Freeze this monitor froze the toolbar's monitor alone; the others stay live.</summary>
    public required string MonitorFrozen { get; init; }

    /// <summary>Text went to the clipboard.</summary>
    public required string TextCopied { get; init; }

    /// <summary>The image chooser is open.</summary>
    public required string ChooseAnImage { get; init; }

    /// <summary>A cut to the clipboard.</summary>
    public required string Cut { get; init; }

    /// <summary>Shapes went to the clipboard.</summary>
    public required string ShapesCopied { get; init; }

    /// <summary>The copy can be pasted here, but no other application gets it.</summary>
    public required string CopiedInsideOnly { get; init; }

    /// <summary>The clipboard failed.</summary>
    public required string TheClipboardCouldNotBeUsed { get; init; }

    /// <summary>The page changed before the paste was ready.</summary>
    public required string PasteCanceledBecauseThePageChanged { get; init; }

    /// <summary>A pasted redaction needs the desktop's picture, which the settings do not allow.</summary>
    public required string DesktopCaptureDisabledUseBlackOut { get; init; }

    /// <summary>The desktop's picture did not arrive in time.</summary>
    public required string DesktopFreezeTimedOutTryAgain { get; init; }

    /// <summary>An image is being added.</summary>
    public required string AddingImage { get; init; }

    /// <summary>No image was added.</summary>
    public required string ImageInsertionCanceledOrTimedOut { get; init; }

    /// <summary>A region has no exact capture of this output.</summary>
    public required string RegionCaptureNeedsExactCapture { get; init; }

    /// <summary>Freeze screen has no exact capture of this output.</summary>
    public required string FreezeScreenRequiresAVerifiedCaptureOfThisOutput { get; init; }

    /// <summary>A colour cannot be picked from the screen.</summary>
    public required string ScreenColorPickingIsUnavailable { get; init; }

    /// <summary>A colour was to be pasted, but the clipboard has none.</summary>
    public required string ClipboardHoldsNoColour { get; init; }

    /// <summary>The command cannot change locked objects.</summary>
    public required string TheSelectionIsLocked { get; init; }

    /// <summary>The command needs a selection.</summary>
    public required string SelectAnObjectFirst { get; init; }

    /// <summary>The command needs more than one object.</summary>
    public required string SelectAtLeastTwoObjects { get; init; }

    /// <summary>Group has nothing to do.</summary>
    public required string TheSelectionIsAlreadyGrouped { get; init; }

    /// <summary>Clear has nothing to do.</summary>
    public required string NoDrawingsToClear { get; init; }

    /// <summary>No more images fit in the drawing.</summary>
    public required string ImageLimitReached { get; init; }

    /// <summary>The images of the drawing take all the space that they may.</summary>
    public required string ImageStorageBudgetFull { get; init; }

    /// <summary>Clear has nothing to do on a page that has only its image.</summary>
    public required string NoDrawingsToClearThePageImageStays { get; init; }

    /// <summary>There is no step to take back.</summary>
    public required string NothingToUndo { get; init; }

    /// <summary>A drawing keeps at least one page.</summary>
    public required string TheLastPageCannotBeDeleted { get; init; }

    /// <summary>There is no deleted page to restore.</summary>
    public required string NoDeletedPage { get; init; }

    /// <summary>The command changed nothing.</summary>
    public required string NoChange { get; init; }

    /// <summary>The selection refused the change.</summary>
    public required string SelectionCannotChangeInCurrentState { get; init; }

    /// <summary>An image of the page was read again.</summary>
    public required string ImageReloaded { get; init; }

    /// <summary>The page's own image was read again.</summary>
    public required string PageImageReloaded { get; init; }

    /// <summary>Crop needs one image.</summary>
    public required string SelectOneImageToCrop { get; init; }

    /// <summary>Crop cannot change a locked image.</summary>
    public required string TheImageIsLocked { get; init; }

    /// <summary>The image could not be read.</summary>
    public required string ImageUnavailableRetryOrRemoveIt { get; init; }

    /// <summary>The removal of a crop.</summary>
    public required string ResetCrop { get; init; }

    /// <summary>The crop of an image.</summary>
    public required string Crop { get; init; }

    /// <summary>The change would make the drawing larger than it may be.</summary>
    public required string ChangeExceedsEditingLimits { get; init; }

    /// <summary>A colour went to the clipboard.</summary>
    public required string ColorCopied { get; init; }

    /// <summary>The steps have no drawing to replay.</summary>
    public required string NothingToReplayTheStepsOnlyChangedTheBackground { get; init; }

    /// <summary>A recording was left unfinished, and how to keep it or drop it.</summary>
    public required string UnfinishedRecordingFound { get; init; }

    /// <summary>The first step of the replay is set.</summary>
    public required string ReplayStartMarked { get; init; }

    /// <summary>The last step of the replay is set.</summary>
    public required string ReplayEndMarked { get; init; }

    /// <summary>The replay has all steps again.</summary>
    public required string ReplayMarksCleared { get; init; }

    /// <summary>The marks leave too little to cut.</summary>
    public required string ACutNeedsTwoSteps { get; init; }

    /// <summary>The playback of steps was stopped.</summary>
    public required string PlaybackStopped { get; init; }

    /// <summary>Undo all reached the first step.</summary>
    public required string UndoAllFinished { get; init; }

    /// <summary>Redo all reached the last step.</summary>
    public required string RedoAllFinished { get; init; }

    /// <summary>The playback of a number of undo steps ended.</summary>
    public required string StepUndoFinished { get; init; }

    /// <summary>The playback of a number of redo steps ended.</summary>
    public required string StepRedoFinished { get; init; }

    /// <summary>A redaction.</summary>
    public required string Redaction { get; init; }

    /// <summary>A redaction needs the desktop's picture, which the settings do not allow.</summary>
    public required string DesktopCaptureDisabledUseSecure { get; init; }

    /// <summary>The redaction is added once the desktop's picture is there.</summary>
    public required string RedactionQueuedWhileTheDesktopFreezes { get; init; }

    /// <summary>The redaction waits for the desktop's picture.</summary>
    public required string FreezingDesktopForRedaction { get; init; }

    /// <summary>The redaction got the Secure mode.</summary>
    public required string RedactionAddedAsSecure { get; init; }

    /// <summary>The page changed before the redaction was ready.</summary>
    public required string RedactionCanceledBecauseItsTargetChanged { get; init; }

    /// <summary>The blur shows a frozen desktop, and how to go back to the live one.</summary>
    public required string DesktopFrozenForBlur { get; init; }

    /// <summary>The desktop's picture failed, so the redaction got the Secure mode.</summary>
    public required string DesktopFreezeFailedRedactionAddedAsSecure { get; init; }

    /// <summary>A region cannot be reviewed without a direct capture of this output.</summary>
    public required string RegionReviewNeedsDirectCaptureOfThisOutput { get; init; }

    /// <summary>The measuring tool.</summary>
    public required string Measure { get; init; }

    /// <summary>Measure closed because the output changed.</summary>
    public required string MeasureOutputChanged { get; init; }

    /// <summary>The screen could not be captured to read its text.</summary>
    public required string ScreenCaptureForTextRecognitionFailed { get; init; }

    /// <summary>The capture did not show the screen exactly.</summary>
    public required string ExactCaptureFailed { get; init; }

    /// <summary>The file has no valid session.</summary>
    public required string TheOpenedSessionWasInvalid { get; init; }

    /// <summary>Escape was pressed as a new shortcut.</summary>
    public required string EscapeClosesPanelsAndCannotBeAShortcut { get; init; }

    /// <summary>The key pressed as a new shortcut is not allowed.</summary>
    public required string ThatKeyCannotBeAShortcut { get; init; }

    /// <summary>Text recognition found nothing.</summary>
    public required string NoTextFound { get; init; }

    /// <summary>Text recognition took too long.</summary>
    public required string TextRecognitionTimedOut { get; init; }

    /// <summary>One object was pasted. {0} is the count.</summary>
    public required string PastedOneFormat { get; init; }

    /// <summary>Objects were pasted. {0} is the count.</summary>
    public required string PastedManyFormat { get; init; }

    /// <summary>One character was copied. {0} is the count and {1} is <see cref="UnreadableMark"/> or empty.</summary>
    public required string CopiedCharactersOneFormat { get; init; }

    /// <summary>Characters were copied. {0} is the count and {1} is <see cref="UnreadableMark"/> or empty.</summary>
    public required string CopiedCharactersManyFormat { get; init; }

    /// <summary>Follows the count when some characters could not be read.</summary>
    public required string UnreadableMark { get; init; }

    /// <summary>Stands for the shortcut of a command that has none.</summary>
    public required string NoShortcut { get; init; }

    /// <summary>Follows a changed shortcut that had one before, which is gone. {0} is the old shortcut.</summary>
    public required string PreviousShortcutRemovedFormat { get; init; }

    /// <summary>Follows a changed shortcut that had another one before. {0} is the old shortcut.</summary>
    public required string PreviousShortcutChangedFormat { get; init; }

    /// <summary>The playback of undo steps. {0} is the number of steps done and {1} the number of all steps.</summary>
    public required string UndoProgressFormat { get; init; }

    /// <summary>The playback of redo steps. {0} is the number of steps done and {1} the number of all steps.</summary>
    public required string RedoProgressFormat { get; init; }

    /// <summary>A colour was picked. {0} is the colour.</summary>
    public required string PickedFormat { get; init; }

    /// <summary>Locked objects were left as they are. {0} is their number.</summary>
    public required string SkippedLockedObjectSFormat { get; init; }

    /// <summary>The command palette has a new size. {0} is the percentage.</summary>
    public required string PaletteSizeFormat { get; init; }

    /// <summary>The toolbar has a new size. {0} is the percentage.</summary>
    public required string ToolbarSizeFormat { get; init; }

    /// <summary>No more pages fit in the drawing. {0} is the limit.</summary>
    public required string PageLimitOfReachedFormat { get; init; }

    /// <summary>No more shapes fit on the page. {0} is the limit.</summary>
    public required string ShapesPerPageLimitReachedFormat { get; init; }

    /// <summary>No more boards fit in the drawing. {0} is the limit.</summary>
    public required string BoardLimitOfReachedFormat { get; init; }

    /// <summary>A file was imported. {0} is its name.</summary>
    public required string ImportedFormat { get; init; }

    /// <summary>All pages of a PDF were imported. {0} is its name and {1} the number of pages.</summary>
    public required string ImportedPdfFormat { get; init; }

    /// <summary>Some pages of a PDF were imported. {0} is its name, {1} the number of pages and {2} the number left out.</summary>
    public required string ImportedPdfPartlyFormat { get; init; }

    /// <summary>The command already has the shortcut that was pressed. {0} is the shortcut.</summary>
    public required string AlreadyItsShortcutFormat { get; init; }

    /// <summary>Another command has the shortcut that was pressed. {0} is the shortcut and {1} the command.</summary>
    public required string AlreadyRunsFormat { get; init; }

    /// <summary>A command lost its shortcut. {0} is the command.</summary>
    public required string HasNoShortcutNowFormat { get; init; }

    /// <summary>A command got a shortcut. {0} is the command and {1} the shortcut.</summary>
    public required string NowRunsOnFormat { get; init; }

    /// <summary>There is no shortcut to remove. {0} is the command.</summary>
    public required string HasNoShortcutFormat { get; init; }

    /// <summary>A shortcut was removed. {0} is the command and {1} the text about its old shortcut.</summary>
    public required string ShortcutClearedWithPreviousFormat { get; init; }

    /// <summary>The default shortcut is not allowed. {0} is the shortcut.</summary>
    public required string NotResetCannotBeItsShortcutFormat { get; init; }

    /// <summary>The configuration has the default shortcut twice. {0} is the shortcut and {1} the other command.</summary>
    public required string NotResetConfigurationAlsoGivesFormat { get; init; }

    /// <summary>Another command has the default shortcut. {0} is the shortcut and {1} the command.</summary>
    public required string NotResetRunsNowFormat { get; init; }

    /// <summary>There is no shortcut to reset. {0} is the command.</summary>
    public required string AlreadyHasItsDefaultShortcutFormat { get; init; }

    /// <summary>A shortcut was reset. {0} is the command, {1} its shortcut and {2} the text about its old one.</summary>
    public required string ShortcutRestoredFormat { get; init; }

    /// <summary>Follows another notice when a shortcut runs another command. {0} is the shortcut and {1} the command.</summary>
    public required string RunsNowFormat { get; init; }

    /// <summary>The change would take a shortcut from a command. {0} is the shortcut and {1} the command.</summary>
    public required string NotChangedWouldBeRemovedFromFormat { get; init; }

    /// <summary>The change would give a shortcut to a command. {0} is the shortcut and {1} the command.</summary>
    public required string NotChangedWouldBeAddedToFormat { get; init; }

    public string Pasted( int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? PastedOneFormat : PastedManyFormat, count );

    public string CopiedCharacters( int count, bool unreadable ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? CopiedCharactersOneFormat : CopiedCharactersManyFormat,
            count, unreadable ? UnreadableMark : "" );

    public string PreviousShortcut( string keys, bool removed ) =>
        string.Format( CultureInfo.InvariantCulture, removed ? PreviousShortcutRemovedFormat : PreviousShortcutChangedFormat, keys );

    public string UndoProgress( int done, int total ) =>
        string.Format( CultureInfo.InvariantCulture, UndoProgressFormat, done, total );

    public string RedoProgress( int done, int total ) =>
        string.Format( CultureInfo.InvariantCulture, RedoProgressFormat, done, total );

    public string Picked( string value ) =>
        string.Format( CultureInfo.InvariantCulture, PickedFormat, value );

    public string SkippedLockedObjectS( int skipped ) =>
        string.Format( CultureInfo.InvariantCulture, SkippedLockedObjectSFormat, skipped );

    public string PaletteSize( int percent ) =>
        string.Format( CultureInfo.InvariantCulture, PaletteSizeFormat, percent );

    public string ToolbarSize( int percent ) =>
        string.Format( CultureInfo.InvariantCulture, ToolbarSizeFormat, percent );

    public string PageLimitOfReached( int sceneLimit ) =>
        string.Format( CultureInfo.InvariantCulture, PageLimitOfReachedFormat, sceneLimit );

    public string ShapesPerPageLimitReached( int limit ) =>
        string.Format( CultureInfo.InvariantCulture, ShapesPerPageLimitReachedFormat, limit );

    public string BoardLimitOfReached( int maxCount ) =>
        string.Format( CultureInfo.InvariantCulture, BoardLimitOfReachedFormat, maxCount );

    public string ImportedPdf( string name, int pages, int leftOut ) => leftOut > 0
        ? string.Format( CultureInfo.InvariantCulture, ImportedPdfPartlyFormat, name, pages, leftOut )
        : string.Format( CultureInfo.InvariantCulture, ImportedPdfFormat, name, pages );

    public string Imported( string name ) =>
        string.Format( CultureInfo.InvariantCulture, ImportedFormat, name );

    public string AlreadyItsShortcut( string display ) =>
        string.Format( CultureInfo.InvariantCulture, AlreadyItsShortcutFormat, display );

    public string AlreadyRuns( string display, string label ) =>
        string.Format( CultureInfo.InvariantCulture, AlreadyRunsFormat, display, label );

    public string HasNoShortcutNow( string label ) =>
        string.Format( CultureInfo.InvariantCulture, HasNoShortcutNowFormat, label );

    public string NowRunsOn( string label, string after ) =>
        string.Format( CultureInfo.InvariantCulture, NowRunsOnFormat, label, after );

    public string HasNoShortcut( string label ) =>
        string.Format( CultureInfo.InvariantCulture, HasNoShortcutFormat, label );

    public string ShortcutClearedWithPrevious( string label, string value ) =>
        string.Format( CultureInfo.InvariantCulture, ShortcutClearedWithPreviousFormat, label, value );

    public string NotResetCannotBeItsShortcut( string display ) =>
        string.Format( CultureInfo.InvariantCulture, NotResetCannotBeItsShortcutFormat, display );

    public string NotResetConfigurationAlsoGives( string display, string label ) =>
        string.Format( CultureInfo.InvariantCulture, NotResetConfigurationAlsoGivesFormat, display, label );

    public string NotResetRunsNow( string display, string label ) =>
        string.Format( CultureInfo.InvariantCulture, NotResetRunsNowFormat, display, label );

    public string AlreadyHasItsDefaultShortcut( string label ) =>
        string.Format( CultureInfo.InvariantCulture, AlreadyHasItsDefaultShortcutFormat, label );

    public string ShortcutRestored( string label, string keys, string previous ) =>
        string.Format( CultureInfo.InvariantCulture, ShortcutRestoredFormat, label, keys, previous );

    public string RunsNow( string display, string label ) =>
        string.Format( CultureInfo.InvariantCulture, RunsNowFormat, display, label );

    public string NotChangedWouldBeRemovedFrom( string display, string label ) =>
        string.Format( CultureInfo.InvariantCulture, NotChangedWouldBeRemovedFromFormat, display, label );

    public string NotChangedWouldBeAddedTo( string display, string label ) =>
        string.Format( CultureInfo.InvariantCulture, NotChangedWouldBeAddedToFormat, display, label );
}
