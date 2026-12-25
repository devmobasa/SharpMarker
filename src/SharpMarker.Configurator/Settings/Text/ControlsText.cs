using System.Globalization;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

/// <summary>
/// Text shared by the Settings controls, including their accessibility names and validation, with one instance for each language. A property
/// whose name ends in <c>Format</c> is a pattern that only the methods of this class fill in.
/// </summary>
public sealed partial class ControlsText
{
    public required ColorCaptionsText QuickColors { get; init; }

    public required string Cut { get; init; }

    public required string Copy { get; init; }

    public required string Paste { get; init; }

    public required string Cancel { get; init; }

    public required string Reset { get; init; }

    public required string Modified { get; init; }

    public required string Empty { get; init; }

    public required string On { get; init; }

    public required string Off { get; init; }

    public required string None { get; init; }

    public required string Choose { get; init; }

    public required string Browse { get; init; }

    /// <summary>Why Browse opens nothing.</summary>
    public required string NoFileDialog { get; init; }

    public required string DrawingColors { get; init; }

    public required string Hex { get; init; }

    public required string HexPlaceholder { get; init; }

    public required string ColorProblem { get; init; }

    public required string EmptyColorHelp { get; init; }

    public required string Lightness { get; init; }

    public required string Chroma { get; init; }

    public required string Hue { get; init; }

    /// <summary>The colour wheel's accessible name.</summary>
    public required string HueAndChroma { get; init; }

    public required string FontUnavailable { get; init; }

    public required string FontCatalogUnavailable { get; init; }

    public required string MoveUp { get; init; }

    public required string MoveDown { get; init; }

    public required string Remove { get; init; }

    public required string ScrollLineUp { get; init; }

    public required string ScrollLineDown { get; init; }

    public required string ScrollPageUp { get; init; }

    public required string ScrollPageDown { get; init; }

    public required string ScrollPosition { get; init; }

    public required string CopySettingKey { get; init; }

    public required string ListSeparator { get; init; }

    public required string ResetOneFormat { get; init; }

    public required string ResetManyFormat { get; init; }

    public required string ResetSettingFormat { get; init; }

    public required string DefaultValueFormat { get; init; }

    public required string BrowseForFormat { get; init; }

    public required string ColorAsHexFormat { get; init; }

    public required string NoColorFormat { get; init; }

    public required string MoveUpItemFormat { get; init; }

    public required string MoveDownItemFormat { get; init; }

    public required string RemoveItemFormat { get; init; }

    public required string NamedFormat { get; init; }

    public required string ChosenFormat { get; init; }

    public required string NumberWithUnitFormat { get; init; }

    public required string LightnessValueFormat { get; init; }

    public required string ChromaValueFormat { get; init; }

    public required string HueValueFormat { get; init; }

    public required string DefaultCaptionFormat { get; init; }

    public required string ResetDefaultFormat { get; init; }

    /// <summary>Whether BrowseFor and NoColor lower-case the supplied label, as English does.</summary>
    public required bool LowercaseLabel { get; init; }

    public required IReadOnlyDictionary<string, string> Colors { get; init; }

    public string ResetQuestion( int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? ResetOneFormat : ResetManyFormat, count );

    public string ResetSetting( string label ) => string.Format( CultureInfo.InvariantCulture, ResetSettingFormat, label );

    public string DefaultValue( string value ) => string.Format( CultureInfo.InvariantCulture, DefaultValueFormat, value );

    public string BrowseFor( string label ) => string.Format( CultureInfo.InvariantCulture, BrowseForFormat, LabelText( label ) );

    public string ColorAsHex( string label ) => string.Format( CultureInfo.InvariantCulture, ColorAsHexFormat, label );

    public string NoColor( string label ) => string.Format( CultureInfo.InvariantCulture, NoColorFormat, LabelText( label ) );

    public string MoveItem( string label, bool up ) =>
        string.Format( CultureInfo.InvariantCulture, up ? MoveUpItemFormat : MoveDownItemFormat, label );

    public string RemoveItem( string label ) => string.Format( CultureInfo.InvariantCulture, RemoveItemFormat, label );

    public string List( IEnumerable<string> items ) => string.Join( ListSeparator, items );

    /// <summary>A control's accessible name with what tells it apart, such as its row or its value; the label alone when there is nothing to add.</summary>
    public string Named( string label, string detail ) =>
        string.IsNullOrWhiteSpace( detail ) ? label : string.Format( CultureInfo.InvariantCulture, NamedFormat, label, detail );

    /// <summary>The accessible name of the choice that is in effect, where the eye sees it from a border.</summary>
    public string Chosen( string label ) => string.Format( CultureInfo.InvariantCulture, ChosenFormat, label );

    public string NumberWithUnit( string value, string? unit ) =>
        unit is null ? value : string.Format( CultureInfo.InvariantCulture, NumberWithUnitFormat, value, unit );

    /// <summary>OKLCH lightness from 0 to 1 as a whole percentage, such as "62%".</summary>
    public string LightnessValue( double lightness ) =>
        string.Format( CultureInfo.InvariantCulture, LightnessValueFormat, OklchReadouts.Percent( lightness ) );

    /// <summary>OKLCH chroma to three decimals, such as "0.193".</summary>
    public string ChromaValue( double chroma ) => string.Format( CultureInfo.InvariantCulture, ChromaValueFormat, chroma );

    /// <summary>A hue in whole degrees, such as "258°".</summary>
    public string HueValue( double hue ) =>
        string.Format( CultureInfo.InvariantCulture, HueValueFormat, OklchReadouts.Degrees( hue ) );

    public string DefaultCaption( string value ) => string.Format( CultureInfo.InvariantCulture, DefaultCaptionFormat, value );

    public string ResetDefault( string value ) => string.Format( CultureInfo.InvariantCulture, ResetDefaultFormat, value );

    private string LabelText( string label ) => LowercaseLabel ? label.ToLowerInvariant( ) : label;
}
