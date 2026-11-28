namespace SharpMarker.Interaction.Localization;

public abstract partial class StyleNoticesText
{
    public abstract string ArrowStyle( global::SharpMarker.Domain.ArrowStyle next );

    public abstract string RedactionStyle( SharpMarker.Domain.RedactionMode mode );

    public abstract string HighlighterOpacity( int value );

    public abstract string SavedPreset( int number, string value );

    public abstract string PresetIsAlreadyEmpty( int number );

    public abstract string ClearedPreset( int number );

    public abstract string PresetIsEmptySavesTheCurrentTool( int number, string save );

    public abstract string Preset( int number );

    public abstract string PresetDescription( int number, string value );

    public abstract string Palette( string name );

    public abstract string DrawingPreset( string name );

    public abstract string UnavailableFonts( string families, int count );

    public abstract string FontIsUnavailableUsingSans( string requested );

    public abstract string FontSelected( string family );

    public abstract string UnavailableCycleFontsSkipped( string? notice );
}

public sealed partial class EnglishStyleNoticesText
{
    private readonly string _arrowStyle;

    private readonly string _redactionStyle;

    private readonly string _highlighterOpacity;

    private readonly string _savedPreset;

    private readonly string _presetIsAlreadyEmpty;

    private readonly string _clearedPreset;

    private readonly string _presetIsEmptySavesTheCurrentTool;

    private readonly string _preset;

    private readonly string _presetDescription;

    private readonly string _palette;

    private readonly string _drawingPreset;

    private readonly string _unavailableRenderingUsesAFallbackStoredText;

    private readonly string _fontsUnavailable;

    private readonly string _fontIsUnavailableUsingSans;

    private readonly string _font;

    private readonly string _unavailableCycleFontsSkipped;

    public override string ArrowStyle( global::SharpMarker.Domain.ArrowStyle next ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _arrowStyle, ArrowStyles[next] );

    public override string RedactionStyle( SharpMarker.Domain.RedactionMode mode ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _redactionStyle, RedactionModes[mode] );

    public override string HighlighterOpacity( int value ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _highlighterOpacity, value );

    public override string SavedPreset( int number, string value ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _savedPreset, number, value );

    public override string PresetIsAlreadyEmpty( int number ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _presetIsAlreadyEmpty, number );

    public override string ClearedPreset( int number ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _clearedPreset, number );

    public override string PresetIsEmptySavesTheCurrentTool( int number, string save ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _presetIsEmptySavesTheCurrentTool, number, save );

    public override string Preset( int number ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _preset, number );

    public override string PresetDescription( int number, string value ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _presetDescription, number, value );

    public override string Palette( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _palette, name );

    public override string DrawingPreset( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _drawingPreset, name );

    public override string UnavailableFonts( string families, int count ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
        count == 1 ? _unavailableRenderingUsesAFallbackStoredText : _fontsUnavailable, families );

    public override string FontIsUnavailableUsingSans( string requested ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _fontIsUnavailableUsingSans, requested );

    public override string FontSelected( string family ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _font, family );

    public override string UnavailableCycleFontsSkipped( string? notice ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _unavailableCycleFontsSkipped, notice );
}
