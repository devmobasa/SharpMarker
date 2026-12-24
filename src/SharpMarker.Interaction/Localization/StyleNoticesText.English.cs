using System.Collections.Frozen;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Localization;

public sealed partial class StyleNoticesText
{
    public static StyleNoticesText English { get; } = new( )
    {
        ArrowStyles = BuildEnglishArrowStyles( ),
        RedactionModes = BuildEnglishRedactionModes( ),
        ArrowStyleFormat = "Arrow style: {0}",
        RedactionStyleFormat = "Redaction style: {0}",
        HighlighterOpacityFormat = "Highlighter opacity {0}%",
        SavedPresetFormat = "Saved preset {0}: {1}",
        PresetIsAlreadyEmptyFormat = "Preset {0} is already empty",
        ClearedPresetFormat = "Cleared preset {0}",
        PresetIsEmptySavesTheCurrentToolFormat = "Preset {0} is empty — {1} saves the current tool there",
        PresetFormat = "Preset {0}",
        PresetDescriptionFormat = "Preset {0}: {1}",
        PaletteFormat = "Palette: {0}",
        DrawingPresetFormat = "Drawing preset: {0}",
        UnavailableRenderingUsesAFallbackStoredTextFormat = "Font '{0}' is unavailable; rendering uses a fallback. Stored text keeps its family.",
        FontsUnavailableFormat = "Fonts '{0}' are unavailable; rendering uses a fallback. Stored text keeps its family.",
        FontIsUnavailableUsingSansFormat = "Font '{0}' is unavailable; using Sans",
        FontFormat = "Font: {0}",
        UnavailableCycleFontsSkippedFormat = "{0} · unavailable cycle fonts skipped",
        RestartArrowLabels = "Restart arrow labels",
        Standard = "Standard",
        Pointy = "Pointy",
        Curved = "Curved",
        End = "End",
        Start = "Start",
        Both = "Both",
        RestartCalloutNumbers = "Restart callout numbers",
        Style = "Style",
        LastPropertyEditDoesNotApply = "The last property edit does not apply to this selection.",
        Font = "Font '",
        Fonts = "Fonts '",
        ChooseAFontFamilyFirst = "Choose a font family first",
        ChooseAValueFirst = "Choose a value first",
        FontCatalogueIsLoadingTryAgainShortly = "Font catalogue is loading; try again shortly",
        NoFontsConfiguredToCycleThrough = "No fonts configured to cycle through",
        NoInstalledCycleFonts = "No configured cycle fonts are installed; choose a font in the picker",
        SelectADrawingFirst = "Select a drawing first",
        PresetChangedForThisRun = "Preset changed for this run; style library persistence is not available yet.",
        FillOn = "Fill on",
        FillOff = "Fill off",
        FillDoesNotApply = "Fill applies to rectangles, ellipses, polygons, callouts and Shape Pen shapes"
    };

    private static FrozenDictionary<ArrowStyle, string> BuildEnglishArrowStyles( ) => Enum
        .GetValues<ArrowStyle>( )
        .ToFrozenDictionary( style => style, ArrowCaption );

    private static string ArrowCaption( ArrowStyle style )
    {
        var value = DrawingChoices.ArrowStyleValue( style );
        var choice = DrawingChoices.ArrowStyles.Single( item => item.Value == value );

        return choice.Caption;
    }

    private static FrozenDictionary<RedactionMode, string> BuildEnglishRedactionModes( ) => Enum
        .GetValues<RedactionMode>( )
        .ToFrozenDictionary( mode => mode, RedactionCaption );

    private static string RedactionCaption( RedactionMode mode )
    {
        var value = DrawingChoices.RedactionModeValue( mode );
        var choice = DrawingChoices.RedactionModes.Single( item => item.Value == value );

        return choice.Caption;
    }
}
