using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>Notices from toggling chrome, presentation and render settings.</summary>
public sealed partial class ChromeNoticesText
{
    public required string PresentationMode { get; init; }

    public required string InputHUDOn { get; init; }

    public required string InputHUDOff { get; init; }

    public required string HaloOnEveryStrokeAndShape { get; init; }

    public required string HaloWhereInkIsHardToSee { get; init; }

    public required string HaloAroundInkOff { get; init; }

    public required string SmartGuidesOn { get; init; }

    public required string SmartGuidesOff { get; init; }

    public required string FloatingBoardPageBadgeOn { get; init; }

    public required string FloatingBoardPageBadgeOff { get; init; }

    public required string ZoomPillOn { get; init; }

    public required string ZoomPillOff { get; init; }

    public required string EnterANameEnterSavesEscapeCancels { get; init; }

    public required string StyleLibraryPersistenceIsNotAvailableYet { get; init; }

    public required string PresenterModeOff { get; init; }

    public required string PresenterMode { get; init; }

    public required string FocusModeOff { get; init; }

    public required string ToolbarAndStatusBarShown { get; init; }

    public required string FocusMode { get; init; }

    public required string PassingThroughOneStrokeDrawn { get; init; }

    public required string PassthroughOff { get; init; }

    public required string Passthrough { get; init; }

    public required string PassthroughLeaveHint { get; init; }

    public required string PassthroughInputReachesTheDesktopUntilDraw { get; init; }

    public required string DrawingPassThroughOrEscapeToStop { get; init; }

    public required string DrawingOneStrokeEscapeToStop { get; init; }

    public required string PassingThroughDrawToDrawAgain { get; init; }

    public required string PassthroughNeedsALayerShellCompositor { get; init; }

    public required string PassthroughNeedsRoomForItsDrawChip { get; init; }

    public required string PassthroughNeedsTheLiveDesktop { get; init; }

    public required string PassthroughNeedsTheLiveDesktopGoLiveFirst { get; init; }

    public required string PassthroughWaitsForWhatIsUnderWayToFinish { get; init; }

    public required string ColourProfileSelectedCanvasPreviewOff { get; init; }

    public required string NormalColours { get; init; }

    public required string ToolDefaultsResetToConfigurationDefaultsDrawingsWerePreserved { get; init; }

    public required string FreezeTheScreenToPreviewSpotlightMagnification { get; init; }

    public required string EverythingIsInThePaletteFormat { get; init; }

    public required string LeftPassthroughFormat { get; init; }

    public required string RenderProfileFormat { get; init; }

    // Formats
    public required string OnFormat { get; init; }

    public required string ToLeaveFormat { get; init; }

    public required string SpotlightFormat { get; init; }

    public required string HighlightRingSizeFormat { get; init; }

    public required string SavingFormat { get; init; }

    public required string InputHudPlaceFormat { get; init; }

    // Profiles
    public required string PrintExported { get; init; }

    public required string PrintCanvas { get; init; }

    public required string ContrastExported { get; init; }

    public required string ContrastCanvas { get; init; }

    public string LeftPassthrough( string notice ) =>
        string.Format( CultureInfo.InvariantCulture, LeftPassthroughFormat, notice );

    public string RenderProfile( string name ) =>
        string.Format( CultureInfo.InvariantCulture, RenderProfileFormat, name );

    public string EverythingIsInThePalette( string key ) =>
        string.Format( CultureInfo.InvariantCulture, EverythingIsInThePaletteFormat, key );

    public string On( string name ) =>
        string.Format( CultureInfo.InvariantCulture, OnFormat, name );

    public string ToLeave( string name, string key ) =>
        string.Format( CultureInfo.InvariantCulture, ToLeaveFormat, name, key );

    public string Spotlight( float spotlightMagnification ) =>
        string.Format( CultureInfo.InvariantCulture, SpotlightFormat, spotlightMagnification );

    public string HighlightRingSize( float radius ) =>
        string.Format( CultureInfo.InvariantCulture, HighlightRingSizeFormat, radius );

    public string Saving( string name, string currentDirectory ) =>
        string.Format( CultureInfo.InvariantCulture, SavingFormat, name, currentDirectory );

    public string InputHudPlace( string place ) =>
        string.Format( CultureInfo.InvariantCulture, InputHudPlaceFormat, place );

    public string PrintProfile( bool exported ) => exported ? PrintExported : PrintCanvas;

    public string HighContrastProfile( bool exported ) => exported ? ContrastExported : ContrastCanvas;
}
