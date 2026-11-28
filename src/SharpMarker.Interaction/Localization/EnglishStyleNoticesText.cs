namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishStyleNoticesText : StyleNoticesText
{
    public EnglishStyleNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        ArrowStyles = BuildArrowStyles( transform );
        RedactionModes = BuildRedactionModes( transform );
        _arrowStyle = transform( "Arrow style: {0}" );
        _redactionStyle = transform( "Redaction style: {0}" );
        _highlighterOpacity = transform( "Highlighter opacity {0}%" );
        _savedPreset = transform( "Saved preset {0}: {1}" );
        _presetIsAlreadyEmpty = transform( "Preset {0} is already empty" );
        _clearedPreset = transform( "Cleared preset {0}" );
        _presetIsEmptySavesTheCurrentTool = transform( "Preset {0} is empty — {1} saves the current tool there" );
        _preset = transform( "Preset {0}" );
        _presetDescription = transform( "Preset {0}: {1}" );
        _palette = transform( "Palette: {0}" );
        _drawingPreset = transform( "Drawing preset: {0}" );
        _unavailableRenderingUsesAFallbackStoredText = transform( "Font '{0}' is unavailable; rendering uses a fallback. Stored text keeps its family." );
        _fontsUnavailable = transform( "Fonts '{0}' are unavailable; rendering uses a fallback. Stored text keeps its family." );
        _fontIsUnavailableUsingSans = transform( "Font '{0}' is unavailable; using Sans" );
        _font = transform( "Font: {0}" );
        _unavailableCycleFontsSkipped = transform( "{0} · unavailable cycle fonts skipped" );
        RestartArrowLabels = transform( "Restart arrow labels" );
        Standard = transform( "Standard" );
        Pointy = transform( "Pointy" );
        Curved = transform( "Curved" );
        End = transform( "End" );
        Start = transform( "Start" );
        Both = transform( "Both" );
        RestartCalloutNumbers = transform( "Restart callout numbers" );
        Style = transform( "Style" );
        LastPropertyEditDoesNotApply = transform( "The last property edit does not apply to this selection." );
        Font = transform( "Font '" );
        Fonts = transform( "Fonts '" );
        ChooseAFontFamilyFirst = transform( "Choose a font family first" );
        ChooseAValueFirst = transform( "Choose a value first" );
        FontCatalogueIsLoadingTryAgainShortly = transform( "Font catalogue is loading; try again shortly" );
        NoFontsConfiguredToCycleThrough = transform( "No fonts configured to cycle through" );
        NoInstalledCycleFonts = transform( "No configured cycle fonts are installed; choose a font in the picker" );
        SelectADrawingFirst = transform( "Select a drawing first" );
        PresetChangedForThisRun = transform( "Preset changed for this run; style library persistence is not available yet." );
        FillOn = transform( "Fill on" );
        FillOff = transform( "Fill off" );
        FillDoesNotApply = transform( "Fill applies to rectangles, ellipses, polygons, callouts and Shape Pen shapes" );
    }

    public override string RestartArrowLabels { get; }

    public override string Standard { get; }

    public override string Pointy { get; }

    public override string Curved { get; }

    public override string End { get; }

    public override string Start { get; }

    public override string Both { get; }

    public override string RestartCalloutNumbers { get; }

    public override string Style { get; }

    public override string LastPropertyEditDoesNotApply { get; }

    public override string Font { get; }

    public override string Fonts { get; }

    public override string ChooseAFontFamilyFirst { get; }

    public override string ChooseAValueFirst { get; }

    public override string FontCatalogueIsLoadingTryAgainShortly { get; }

    public override string NoFontsConfiguredToCycleThrough { get; }

    public override string NoInstalledCycleFonts { get; }

    public override string SelectADrawingFirst { get; }

    public override string PresetChangedForThisRun { get; }

    public override string FillOn { get; }

    public override string FillOff { get; }

    public override string FillDoesNotApply { get; }
}
