namespace SharpMarker.Interaction.Localization;

/// <summary>Reasons a command cannot run now.</summary>
public abstract partial class RefusalsText
{
    public abstract string PageLimit( int maximum );

    public abstract string BoardLimit( int maximum );

    public abstract string NoBoard( int number );

    public abstract string CloseReviewFirst { get; }

    public abstract string FinishTypingFirst { get; }

    public abstract string FinishOrCancelTheCrop { get; }

    public abstract string FinishThePointerInteractionBeforeChangingTheEraser { get; }

    public abstract string EnableTheToolbarInTheConfiguratorFirst { get; }

    public abstract string SessionSavingIsDisabled { get; }

    public abstract string CaptureIsDisabledInConfig { get; }

    public abstract string PDFExportIsDisabledInConfig { get; }

    public abstract string SVGExportIsDisabledInConfig { get; }

    public abstract string PNGExportIsDisabledInConfig { get; }

    public abstract string QuickHelpNeedsVisibleChrome { get; }

    public abstract string TourNeedsVisibleChrome { get; }

    public abstract string PresenterModeKeepsTheLaser { get; }

    public abstract string OnlyWhileZoomed { get; }

    public abstract string TheBoardIsWhereItStarted { get; }

    public abstract string AlreadyAtTheLargestZoom { get; }

    public abstract string OnlyOnTheLiveDesktop { get; }

    public abstract string FinishComposingTextFirst { get; }

    public abstract string FinishCroppingWithEnterOrCancelWithEscape { get; }

    public abstract string FinishThePolygonFirst { get; }

    public abstract string FinishThePointerInteractionFirst { get; }

    public abstract string FinishTheCurrentOperationFirst { get; }

    public abstract string SelectObjectsToCopy { get; }

    public abstract string TheSelectionIsLocked { get; }

    public abstract string SelectOneImage { get; }

    public abstract string TheImageIsLocked { get; }

    public abstract string NothingToUndoDeletePageForImage { get; }

    public abstract string NothingToUndo { get; }

    public abstract string NothingToRedo { get; }

    public abstract string NothingToReplay { get; }

    public abstract string RecordingBusy { get; }

    public abstract string StopTheRecordingFirst { get; }

    public abstract string NoUnfinishedRecording { get; }

    public abstract string NoReplayMarks { get; }

    public abstract string ChooseTheSelectToolFirst { get; }

    public abstract string SelectAnObjectFirst { get; }

    public abstract string TheSelectionIsAlreadyGrouped { get; }

    public abstract string SelectAtLeastTwoObjects { get; }

    public abstract string SelectAtLeastThreeObjects { get; }

    public abstract string SelectAGroupFirst { get; }

    public abstract string SelectOneTextObject { get; }

    public abstract string ThereIsNoRepeatableObjectActionForThisSelection { get; }

    public abstract string ChooseAStylePresetFirst { get; }

    public abstract string LiveDesktopBoardCannotBeDuplicated { get; }

    public abstract string TheLiveDesktopSBoardStays { get; }

    public abstract string NoDeletedBoard { get; }

    public abstract string ThisPageShowsItsBoardAlready { get; }

    public abstract string AlreadyTheFirstPinnedBoard { get; }

    public abstract string AlreadyTheFirstBoard { get; }

    public abstract string AlreadyTheLastPinnedBoard { get; }

    public abstract string AlreadyTheLastBoard { get; }

    public abstract string NoOtherBoard { get; }

    public abstract string APictureStaysOffTheLiveDesktop { get; }

    public abstract string AlreadyAtTheFirstPage { get; }

    public abstract string AlreadyAtTheLastPage { get; }

    public abstract string NoDeletedPage { get; }

    public abstract string NoPageToGoBackTo { get; }

    public abstract string NothingOnThisPageToExport { get; }

    public abstract string NothingOnThisBoardToExport { get; }

    public abstract string NothingOnAnyPageToExport { get; }

    public abstract string FinishTheCurrentOperationBeforeImportingAnImage { get; }

    public abstract string FinishTheCurrentGestureFirst { get; }

    public abstract string MovingBetweenMonitorsIsDisabledInSettings { get; }

    public abstract string CloseReviewBeforeMovingToAnotherMonitor { get; }

    public abstract string GoLiveAndResetZoomBeforeMovingMonitor { get; }

    public abstract string FinishTheCurrentOperationBeforeMovingToAnotherMonitor { get; }

    public abstract string NoOtherMonitorIsConnected { get; }

    public abstract string MovingBetweenMonitorsNeedsALayerShellOrFullscreen { get; }
}
