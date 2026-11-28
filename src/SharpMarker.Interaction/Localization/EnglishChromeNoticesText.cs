namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishChromeNoticesText : ChromeNoticesText
{
    private readonly string _everythingIsInThePalette;

    private readonly string _leftPassthrough;

    private readonly string _renderProfile;

    public EnglishChromeNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _printExported = transform( "Print colours: the drawing as on white paper, and so exported" );
        _printCanvas = transform( "Print colours: the drawing as on white paper" );
        _contrastExported = transform( "High-contrast colours: ink stands out from its board, and so exported" );
        _contrastCanvas = transform( "High-contrast colours: ink stands out from its board" );
        _on = transform( "{0} on" );
        _toLeave = transform( "{0} · {1} to leave" );
        _spotlight = transform( "Spotlight {0:0.##}×" );
        _highlightRingSize = transform( "Highlight ring size: {0:0.##} px" );
        _saving = transform( "Saving {0}{1}" );
        _inputHudPlace = transform( "Input HUD position: {0}" );
        _leftPassthrough = transform( "{0} · Passthrough off" );
        _renderProfile = transform( "Render profile: {0}" );
        PresentationMode = transform( "Presentation mode" );
        InputHUDOn = transform( "Input HUD on" );
        InputHUDOff = transform( "Input HUD off" );
        HaloOnEveryStrokeAndShape = transform( "Halo around ink: on every stroke and shape" );
        HaloWhereInkIsHardToSee = transform( "Halo around ink: where the ink is hard to see" );
        HaloAroundInkOff = transform( "Halo around ink off" );
        SmartGuidesOn = transform( "Smart guides on" );
        SmartGuidesOff = transform( "Smart guides off" );
        FloatingBoardPageBadgeOn = transform( "Floating board/page badge on" );
        FloatingBoardPageBadgeOff = transform( "Floating board/page badge off" );
        ZoomPillOn = transform( "Zoom pill on" );
        ZoomPillOff = transform( "Zoom pill off" );
        EnterANameEnterSavesEscapeCancels = transform( "Enter a name; Enter saves, Escape cancels." );
        StyleLibraryPersistenceIsNotAvailableYet = transform( "Style library persistence is not available yet." );
        PresenterModeOff = transform( "Presenter mode off" );
        PresenterMode = transform( "Presenter mode" );
        FocusModeOff = transform( "Focus mode off" );
        _everythingIsInThePalette = transform( "Toolbar hidden. Everything is still in the palette: {0}" );
        ToolbarAndStatusBarShown = transform( "Toolbar and status bar shown" );
        FocusMode = transform( "Focus mode" );
        PassingThroughOneStrokeDrawn = transform( "Passing through · one stroke drawn" );
        PassthroughOff = transform( "Passthrough off" );
        Passthrough = transform( "Passthrough" );
        PassthroughLeaveHint = transform(
            "Passthrough · leave with your passthrough binding or wayscriber --passthrough" );
        PassthroughInputReachesTheDesktopUntilDraw = transform( "Passthrough · input reaches the desktop until Draw" );
        DrawingPassThroughOrEscapeToStop = transform( "Drawing · Pass through or Escape to stop" );
        DrawingOneStrokeEscapeToStop = transform( "Drawing one stroke · Escape to stop" );
        PassingThroughDrawToDrawAgain = transform( "Passing through · Draw to draw again" );
        PassthroughNeedsALayerShellCompositor = transform( "Passthrough needs a layer-shell compositor" );
        PassthroughNeedsRoomForItsDrawChip = transform( "Passthrough needs room for its Draw chip" );
        PassthroughNeedsTheLiveDesktop = transform( "Passthrough needs the live desktop" );
        PassthroughNeedsTheLiveDesktopGoLiveFirst = transform( "Passthrough needs the live desktop · go live first" );
        PassthroughWaitsForWhatIsUnderWayToFinish = transform( "Passthrough waits for what is under way to finish" );
        ColourProfileSelectedCanvasPreviewOff = transform( "Colour profile selected (canvas preview off)" );
        NormalColours = transform( "Normal colours" );
        ToolDefaultsResetToConfigurationDefaultsDrawingsWerePreserved = transform( "Tool defaults reset to configuration defaults; drawings were preserved" );
        FreezeTheScreenToPreviewSpotlightMagnification = transform( "Freeze the screen to preview spotlight magnification." );
    }

    public override string LeftPassthrough( string notice ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _leftPassthrough, notice );

    public override string RenderProfile( string name ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _renderProfile, name );

    public override string PresentationMode { get; }

    public override string InputHUDOn { get; }

    public override string InputHUDOff { get; }

    public override string HaloOnEveryStrokeAndShape { get; }

    public override string HaloWhereInkIsHardToSee { get; }

    public override string HaloAroundInkOff { get; }

    public override string SmartGuidesOn { get; }

    public override string SmartGuidesOff { get; }

    public override string FloatingBoardPageBadgeOn { get; }

    public override string FloatingBoardPageBadgeOff { get; }

    public override string ZoomPillOn { get; }

    public override string ZoomPillOff { get; }

    public override string EnterANameEnterSavesEscapeCancels { get; }

    public override string StyleLibraryPersistenceIsNotAvailableYet { get; }

    public override string PresenterModeOff { get; }

    public override string PresenterMode { get; }

    public override string FocusModeOff { get; }

    public override string EverythingIsInThePalette( string key ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _everythingIsInThePalette, key );

    public override string ToolbarAndStatusBarShown { get; }

    public override string FocusMode { get; }

    public override string PassingThroughOneStrokeDrawn { get; }

    public override string PassthroughOff { get; }

    public override string Passthrough { get; }

    public override string PassthroughLeaveHint { get; }

    public override string PassthroughInputReachesTheDesktopUntilDraw { get; }

    public override string DrawingPassThroughOrEscapeToStop { get; }

    public override string DrawingOneStrokeEscapeToStop { get; }

    public override string PassingThroughDrawToDrawAgain { get; }

    public override string PassthroughNeedsALayerShellCompositor { get; }

    public override string PassthroughNeedsRoomForItsDrawChip { get; }

    public override string PassthroughNeedsTheLiveDesktop { get; }

    public override string PassthroughNeedsTheLiveDesktopGoLiveFirst { get; }

    public override string PassthroughWaitsForWhatIsUnderWayToFinish { get; }

    public override string ColourProfileSelectedCanvasPreviewOff { get; }

    public override string NormalColours { get; }

    public override string ToolDefaultsResetToConfigurationDefaultsDrawingsWerePreserved { get; }

    public override string FreezeTheScreenToPreviewSpotlightMagnification { get; }
}
