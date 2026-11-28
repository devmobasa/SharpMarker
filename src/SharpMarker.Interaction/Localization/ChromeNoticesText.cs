namespace SharpMarker.Interaction.Localization;

/// <summary>Notices from toggling chrome, presentation and render settings.</summary>
public abstract partial class ChromeNoticesText
{
    public abstract string LeftPassthrough( string notice );

    public abstract string RenderProfile( string name );

    public abstract string PresentationMode { get; }

    public abstract string InputHUDOn { get; }

    public abstract string InputHUDOff { get; }

    public abstract string HaloOnEveryStrokeAndShape { get; }

    public abstract string HaloWhereInkIsHardToSee { get; }

    public abstract string HaloAroundInkOff { get; }

    public abstract string SmartGuidesOn { get; }

    public abstract string SmartGuidesOff { get; }

    public abstract string FloatingBoardPageBadgeOn { get; }

    public abstract string FloatingBoardPageBadgeOff { get; }

    public abstract string ZoomPillOn { get; }

    public abstract string ZoomPillOff { get; }

    public abstract string EnterANameEnterSavesEscapeCancels { get; }

    public abstract string StyleLibraryPersistenceIsNotAvailableYet { get; }

    public abstract string PresenterModeOff { get; }

    public abstract string PresenterMode { get; }

    public abstract string FocusModeOff { get; }

    public abstract string EverythingIsInThePalette( string key );

    public abstract string ToolbarAndStatusBarShown { get; }

    public abstract string FocusMode { get; }

    public abstract string PassingThroughOneStrokeDrawn { get; }

    public abstract string PassthroughOff { get; }

    public abstract string Passthrough { get; }

    public abstract string PassthroughLeaveHint { get; }

    public abstract string PassthroughInputReachesTheDesktopUntilDraw { get; }

    public abstract string DrawingPassThroughOrEscapeToStop { get; }

    public abstract string DrawingOneStrokeEscapeToStop { get; }

    public abstract string PassingThroughDrawToDrawAgain { get; }

    public abstract string PassthroughNeedsALayerShellCompositor { get; }

    public abstract string PassthroughNeedsRoomForItsDrawChip { get; }

    public abstract string PassthroughNeedsTheLiveDesktop { get; }

    public abstract string PassthroughNeedsTheLiveDesktopGoLiveFirst { get; }

    public abstract string PassthroughWaitsForWhatIsUnderWayToFinish { get; }

    public abstract string ColourProfileSelectedCanvasPreviewOff { get; }

    public abstract string NormalColours { get; }

    public abstract string ToolDefaultsResetToConfigurationDefaultsDrawingsWerePreserved { get; }

    public abstract string FreezeTheScreenToPreviewSpotlightMagnification { get; }
}
