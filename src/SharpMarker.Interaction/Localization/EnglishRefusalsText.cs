using SharpMarker.Interaction.Commands;
namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishRefusalsText : RefusalsText
{
    private readonly string _pageLimit;

    private readonly string _boardLimit;

    private readonly string _noBoard;

    public EnglishRefusalsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Reasons = System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary( Enum.GetValues<RefusalReason>( ), reason => reason,
             reason => transform( reason.ToString( ) ) );
        _pageLimit = transform( "Page limit of {0} reached" );
        _boardLimit = transform( "Board limit of {0} reached" );
        _noBoard = transform( "No board {0}" );
        CloseReviewFirst = transform( "Close review first" );
        FinishTypingFirst = transform( "Finish typing first" );
        FinishOrCancelTheCrop = transform( "Finish or cancel the crop" );
        FinishThePointerInteractionBeforeChangingTheEraser = transform( "Finish the pointer interaction before changing the eraser" );
        EnableTheToolbarInTheConfiguratorFirst = transform( "Enable the toolbar in the Configurator first" );
        SessionSavingIsDisabled = transform( "Session saving is disabled" );
        CaptureIsDisabledInConfig = transform( "Capture is disabled in config." );
        PDFExportIsDisabledInConfig = transform( "PDF export is disabled in config." );
        SVGExportIsDisabledInConfig = transform( "SVG export is disabled in config." );
        PNGExportIsDisabledInConfig = transform( "PNG export is disabled in config." );
        QuickHelpNeedsVisibleChrome = transform( "Leave Presenter, Focus or passthrough mode to see quick help" );
        TourNeedsVisibleChrome = transform( "Leave Presenter, Focus or passthrough mode to see the tour" );
        PresenterModeKeepsTheLaser = transform( "Presenter mode keeps the Laser; leave it to choose another tool" );
        OnlyWhileZoomed = transform( "Only while zoomed" );
        TheBoardIsWhereItStarted = transform( "The board is where it started" );
        AlreadyAtTheLargestZoom = transform( "Already at the largest zoom" );
        OnlyOnTheLiveDesktop = transform( "Only on the live desktop" );
        FinishComposingTextFirst = transform( "Finish composing text first" );
        FinishCroppingWithEnterOrCancelWithEscape = transform( "Finish cropping with Enter or cancel with Escape" );
        FinishThePolygonFirst = transform( "Finish the polygon first" );
        FinishThePointerInteractionFirst = transform( "Finish the pointer interaction first" );
        FinishTheCurrentOperationFirst = transform( "Finish the current operation first" );
        SelectObjectsToCopy = transform( "Select objects to copy" );
        TheSelectionIsLocked = transform( "The selection is locked" );
        SelectOneImage = transform( "Select one image" );
        TheImageIsLocked = transform( "The image is locked" );
        NothingToUndoDeletePageForImage = transform( "Nothing to undo. Delete the page to remove its image." );
        NothingToUndo = transform( "Nothing to undo" );
        NothingToRedo = transform( "Nothing to redo" );
        NothingToReplay = transform( "Nothing to replay" );
        RecordingBusy = transform( "The recording is starting or saving" );
        StopTheRecordingFirst = transform( "Stop the recording first" );
        NoUnfinishedRecording = transform( "No unfinished recording" );
        NoReplayMarks = transform( "No replay marks to clear" );
        ChooseTheSelectToolFirst = transform( "Choose the Select tool first" );
        SelectAnObjectFirst = transform( "Select an object first" );
        TheSelectionIsAlreadyGrouped = transform( "The selection is already grouped" );
        SelectAtLeastTwoObjects = transform( "Select at least two objects" );
        SelectAtLeastThreeObjects = transform( "Select at least three objects" );
        SelectAGroupFirst = transform( "Select a group first" );
        SelectOneTextObject = transform( "Select one text object" );
        ThereIsNoRepeatableObjectActionForThisSelection = transform( "There is no repeatable object action for this selection." );
        ChooseAStylePresetFirst = transform( "Choose a style preset first" );
        LiveDesktopBoardCannotBeDuplicated = transform( "The live desktop's board cannot be duplicated" );
        TheLiveDesktopSBoardStays = transform( "The live desktop's board stays" );
        NoDeletedBoard = transform( "No deleted board" );
        ThisPageShowsItsBoardAlready = transform( "This page shows its board already" );
        AlreadyTheFirstPinnedBoard = transform( "Already the first pinned board" );
        AlreadyTheFirstBoard = transform( "Already the first board" );
        AlreadyTheLastPinnedBoard = transform( "Already the last pinned board" );
        AlreadyTheLastBoard = transform( "Already the last board" );
        NoOtherBoard = transform( "No other board" );
        APictureStaysOffTheLiveDesktop = transform( "A picture stays off the live desktop" );
        AlreadyAtTheFirstPage = transform( "Already at the first page" );
        AlreadyAtTheLastPage = transform( "Already at the last page" );
        NoDeletedPage = transform( "No deleted page" );
        NoPageToGoBackTo = transform( "No page to go back to" );
        NothingOnThisPageToExport = transform( "Nothing on this page to export" );
        NothingOnThisBoardToExport = transform( "Nothing on this board to export" );
        NothingOnAnyPageToExport = transform( "Nothing on any page to export" );
        FinishTheCurrentOperationBeforeImportingAnImage = transform( "Finish the current operation before importing an image." );
        FinishTheCurrentGestureFirst = transform( "Finish the current gesture first" );
        MovingBetweenMonitorsIsDisabledInSettings = transform( "Moving between monitors is disabled in Settings" );
        CloseReviewBeforeMovingToAnotherMonitor = transform( "Close review before moving to another monitor" );
        GoLiveAndResetZoomBeforeMovingMonitor = transform( "Go live and reset zoom before moving to another monitor" );
        FinishTheCurrentOperationBeforeMovingToAnotherMonitor = transform( "Finish the current operation before moving to another monitor" );
        NoOtherMonitorIsConnected = transform( "No other monitor is connected" );
        MovingBetweenMonitorsNeedsALayerShellOrFullscreen = transform( "Moving between monitors needs a layer-shell or fullscreen overlay" );
    }

    public override string PageLimit( int maximum ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _pageLimit, maximum );

    public override string BoardLimit( int maximum ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _boardLimit, maximum );

    public override string NoBoard( int number ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _noBoard, number );

    public override string CloseReviewFirst { get; }

    public override string FinishTypingFirst { get; }

    public override string FinishOrCancelTheCrop { get; }

    public override string FinishThePointerInteractionBeforeChangingTheEraser { get; }

    public override string EnableTheToolbarInTheConfiguratorFirst { get; }

    public override string SessionSavingIsDisabled { get; }

    public override string CaptureIsDisabledInConfig { get; }

    public override string PDFExportIsDisabledInConfig { get; }

    public override string SVGExportIsDisabledInConfig { get; }

    public override string PNGExportIsDisabledInConfig { get; }

    public override string QuickHelpNeedsVisibleChrome { get; }

    public override string TourNeedsVisibleChrome { get; }

    public override string PresenterModeKeepsTheLaser { get; }

    public override string OnlyWhileZoomed { get; }

    public override string TheBoardIsWhereItStarted { get; }

    public override string AlreadyAtTheLargestZoom { get; }

    public override string OnlyOnTheLiveDesktop { get; }

    public override string FinishComposingTextFirst { get; }

    public override string FinishCroppingWithEnterOrCancelWithEscape { get; }

    public override string FinishThePolygonFirst { get; }

    public override string FinishThePointerInteractionFirst { get; }

    public override string FinishTheCurrentOperationFirst { get; }

    public override string SelectObjectsToCopy { get; }

    public override string TheSelectionIsLocked { get; }

    public override string SelectOneImage { get; }

    public override string TheImageIsLocked { get; }

    public override string NothingToUndoDeletePageForImage { get; }

    public override string NothingToUndo { get; }

    public override string NothingToRedo { get; }

    public override string NothingToReplay { get; }

    public override string RecordingBusy { get; }

    public override string StopTheRecordingFirst { get; }

    public override string NoUnfinishedRecording { get; }

    public override string NoReplayMarks { get; }

    public override string ChooseTheSelectToolFirst { get; }

    public override string SelectAnObjectFirst { get; }

    public override string TheSelectionIsAlreadyGrouped { get; }

    public override string SelectAtLeastTwoObjects { get; }

    public override string SelectAtLeastThreeObjects { get; }

    public override string SelectAGroupFirst { get; }

    public override string SelectOneTextObject { get; }

    public override string ThereIsNoRepeatableObjectActionForThisSelection { get; }

    public override string ChooseAStylePresetFirst { get; }

    public override string LiveDesktopBoardCannotBeDuplicated { get; }

    public override string TheLiveDesktopSBoardStays { get; }

    public override string NoDeletedBoard { get; }

    public override string ThisPageShowsItsBoardAlready { get; }

    public override string AlreadyTheFirstPinnedBoard { get; }

    public override string AlreadyTheFirstBoard { get; }

    public override string AlreadyTheLastPinnedBoard { get; }

    public override string AlreadyTheLastBoard { get; }

    public override string NoOtherBoard { get; }

    public override string APictureStaysOffTheLiveDesktop { get; }

    public override string AlreadyAtTheFirstPage { get; }

    public override string AlreadyAtTheLastPage { get; }

    public override string NoDeletedPage { get; }

    public override string NoPageToGoBackTo { get; }

    public override string NothingOnThisPageToExport { get; }

    public override string NothingOnThisBoardToExport { get; }

    public override string NothingOnAnyPageToExport { get; }

    public override string FinishTheCurrentOperationBeforeImportingAnImage { get; }

    public override string FinishTheCurrentGestureFirst { get; }

    public override string MovingBetweenMonitorsIsDisabledInSettings { get; }

    public override string CloseReviewBeforeMovingToAnotherMonitor { get; }

    public override string GoLiveAndResetZoomBeforeMovingMonitor { get; }

    public override string FinishTheCurrentOperationBeforeMovingToAnotherMonitor { get; }

    public override string NoOtherMonitorIsConnected { get; }

    public override string MovingBetweenMonitorsNeedsALayerShellOrFullscreen { get; }
}
