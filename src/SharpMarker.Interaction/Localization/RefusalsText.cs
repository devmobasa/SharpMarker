using System.Globalization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Localization;

/// <summary>Reasons a command cannot run now.</summary>
public sealed partial class RefusalsText
{
    public required string PageLimitFormat { get; init; }

    public required string BoardLimitFormat { get; init; }

    public required string NoBoardFormat { get; init; }

    public required string CloseReviewFirst { get; init; }

    public required string FinishTypingFirst { get; init; }

    public required string FinishOrCancelTheCrop { get; init; }

    public required string FinishThePointerInteractionBeforeChangingTheEraser { get; init; }

    public required string EnableTheToolbarInSettingsFirst { get; init; }

    public required string SessionSavingIsDisabled { get; init; }

    public required string CaptureIsDisabledInConfig { get; init; }

    public required string PDFExportIsDisabledInConfig { get; init; }

    public required string SVGExportIsDisabledInConfig { get; init; }

    public required string PNGExportIsDisabledInConfig { get; init; }

    public required string QuickHelpNeedsVisibleChrome { get; init; }

    public required string TourNeedsVisibleChrome { get; init; }

    public required string PresenterModeKeepsTheLaser { get; init; }

    public required string OnlyWhileZoomed { get; init; }

    public required string TheBoardIsWhereItStarted { get; init; }

    public required string AlreadyAtTheLargestZoom { get; init; }

    public required string OnlyOnTheLiveDesktop { get; init; }

    public required string FinishComposingTextFirst { get; init; }

    public required string FinishCroppingWithEnterOrCancelWithEscape { get; init; }

    public required string FinishThePolygonFirst { get; init; }

    public required string FinishThePointerInteractionFirst { get; init; }

    public required string FinishTheCurrentOperationFirst { get; init; }

    public required string SelectObjectsToCopy { get; init; }

    public required string TheSelectionIsLocked { get; init; }

    public required string SelectOneImage { get; init; }

    public required string TheImageIsLocked { get; init; }

    public required string NothingToUndoDeletePageForImage { get; init; }

    public required string NothingToUndo { get; init; }

    public required string NothingToRedo { get; init; }

    public required string NothingToReplay { get; init; }

    public required string RecordingBusy { get; init; }

    public required string StopTheRecordingFirst { get; init; }

    public required string NoUnfinishedRecording { get; init; }

    public required string NoReplayMarks { get; init; }

    public required string ChooseTheSelectToolFirst { get; init; }

    public required string SelectAnObjectFirst { get; init; }

    public required string TheSelectionIsAlreadyGrouped { get; init; }

    public required string SelectAtLeastTwoObjects { get; init; }

    public required string SelectAtLeastThreeObjects { get; init; }

    public required string SelectAGroupFirst { get; init; }

    public required string SelectOneTextObject { get; init; }

    public required string ThereIsNoRepeatableObjectActionForThisSelection { get; init; }

    public required string ChooseAStylePresetFirst { get; init; }

    public required string LiveDesktopBoardCannotBeDuplicated { get; init; }

    public required string TheLiveDesktopSBoardStays { get; init; }

    public required string NoDeletedBoard { get; init; }

    public required string AlreadyTheFirstPinnedBoard { get; init; }

    public required string AlreadyTheFirstBoard { get; init; }

    public required string AlreadyTheLastPinnedBoard { get; init; }

    public required string AlreadyTheLastBoard { get; init; }

    public required string NoOtherBoard { get; init; }

    public required string APictureStaysOffTheLiveDesktop { get; init; }

    public required string AlreadyAtTheFirstPage { get; init; }

    public required string AlreadyAtTheLastPage { get; init; }

    public required string NoDeletedPage { get; init; }

    public required string NoPageToGoBackTo { get; init; }

    public required string NothingOnThisPageToExport { get; init; }

    public required string NothingOnThisBoardToExport { get; init; }

    public required string NothingOnAnyPageToExport { get; init; }

    public required string FinishTheCurrentOperationBeforeImportingAnImage { get; init; }

    public required string FinishTheCurrentGestureFirst { get; init; }

    public required string MovingBetweenMonitorsIsDisabledInSettings { get; init; }

    public required string CloseReviewBeforeMovingToAnotherMonitor { get; init; }

    public required string GoLiveAndResetZoomBeforeMovingMonitor { get; init; }

    public required string FinishTheCurrentOperationBeforeMovingToAnotherMonitor { get; init; }

    public required string NoOtherMonitorIsConnected { get; init; }

    public required string MovingBetweenMonitorsNeedsALayerShellOrFullscreen { get; init; }

    // Reasons
    public required IReadOnlyDictionary<RefusalReason, string> Reasons { get; init; }

    public string PageLimit( int maximum ) =>
        string.Format( CultureInfo.InvariantCulture, PageLimitFormat, maximum );

    public string BoardLimit( int maximum ) =>
        string.Format( CultureInfo.InvariantCulture, BoardLimitFormat, maximum );

    public string NoBoard( int number ) =>
        string.Format( CultureInfo.InvariantCulture, NoBoardFormat, number );
}
