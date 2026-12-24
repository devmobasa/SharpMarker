using System.Globalization;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Localization;

/// <summary>Notices from style commands and their choice captions.</summary>
public sealed partial class StyleNoticesText
{
    public required string RestartArrowLabels { get; init; }

    public required string Standard { get; init; }

    public required string Pointy { get; init; }

    public required string Curved { get; init; }

    public required string End { get; init; }

    public required string Start { get; init; }

    public required string Both { get; init; }

    public required string RestartCalloutNumbers { get; init; }

    public required string Style { get; init; }

    public required string LastPropertyEditDoesNotApply { get; init; }

    public required string Font { get; init; }

    public required string Fonts { get; init; }

    public required string ChooseAFontFamilyFirst { get; init; }

    /// <summary>A value command, such as Set drawing color, was run without a value it can read.</summary>
    public required string ChooseAValueFirst { get; init; }

    public required string FontCatalogueIsLoadingTryAgainShortly { get; init; }

    public required string NoFontsConfiguredToCycleThrough { get; init; }

    public required string NoInstalledCycleFonts { get; init; }

    public required string SelectADrawingFirst { get; init; }

    public required string PresetChangedForThisRun { get; init; }

    public required string FillOn { get; init; }

    public required string FillOff { get; init; }

    public required string FillDoesNotApply { get; init; }

    // Choices
    public required IReadOnlyDictionary<ArrowStyle, string> ArrowStyles { get; init; }

    public required IReadOnlyDictionary<RedactionMode, string> RedactionModes { get; init; }

    // Formats
    public required string ArrowStyleFormat { get; init; }

    public required string RedactionStyleFormat { get; init; }

    public required string HighlighterOpacityFormat { get; init; }

    public required string SavedPresetFormat { get; init; }

    public required string PresetIsAlreadyEmptyFormat { get; init; }

    public required string ClearedPresetFormat { get; init; }

    public required string PresetIsEmptySavesTheCurrentToolFormat { get; init; }

    public required string PresetFormat { get; init; }

    public required string PresetDescriptionFormat { get; init; }

    public required string PaletteFormat { get; init; }

    public required string DrawingPresetFormat { get; init; }

    public required string UnavailableRenderingUsesAFallbackStoredTextFormat { get; init; }

    public required string FontsUnavailableFormat { get; init; }

    public required string FontIsUnavailableUsingSansFormat { get; init; }

    public required string FontFormat { get; init; }

    public required string UnavailableCycleFontsSkippedFormat { get; init; }

    public string ArrowStyle( ArrowStyle next ) =>
        string.Format( CultureInfo.InvariantCulture, ArrowStyleFormat, ArrowStyles[next] );

    public string RedactionStyle( RedactionMode mode ) =>
        string.Format( CultureInfo.InvariantCulture, RedactionStyleFormat, RedactionModes[mode] );

    public string HighlighterOpacity( int value ) =>
        string.Format( CultureInfo.InvariantCulture, HighlighterOpacityFormat, value );

    public string SavedPreset( int number, string value ) =>
        string.Format( CultureInfo.InvariantCulture, SavedPresetFormat, number, value );

    public string PresetIsAlreadyEmpty( int number ) =>
        string.Format( CultureInfo.InvariantCulture, PresetIsAlreadyEmptyFormat, number );

    public string ClearedPreset( int number ) =>
        string.Format( CultureInfo.InvariantCulture, ClearedPresetFormat, number );

    public string PresetIsEmptySavesTheCurrentTool( int number, string save ) =>
        string.Format( CultureInfo.InvariantCulture, PresetIsEmptySavesTheCurrentToolFormat, number, save );

    public string Preset( int number ) =>
        string.Format( CultureInfo.InvariantCulture, PresetFormat, number );

    public string PresetDescription( int number, string value ) =>
        string.Format( CultureInfo.InvariantCulture, PresetDescriptionFormat, number, value );

    public string Palette( string name ) =>
        string.Format( CultureInfo.InvariantCulture, PaletteFormat, name );

    public string DrawingPreset( string name ) =>
        string.Format( CultureInfo.InvariantCulture, DrawingPresetFormat, name );

    public string UnavailableFonts( string families, int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? UnavailableRenderingUsesAFallbackStoredTextFormat : FontsUnavailableFormat, families );

    public string FontIsUnavailableUsingSans( string requested ) =>
        string.Format( CultureInfo.InvariantCulture, FontIsUnavailableUsingSansFormat, requested );

    public string FontSelected( string family ) =>
        string.Format( CultureInfo.InvariantCulture, FontFormat, family );

    public string UnavailableCycleFontsSkipped( string? notice ) =>
        string.Format( CultureInfo.InvariantCulture, UnavailableCycleFontsSkippedFormat, notice );
}
