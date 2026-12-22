using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

/// <summary>Text shared by the Settings controls, including their accessibility names and validation.</summary>
public abstract partial class ControlsText
{
    internal abstract SharpMarker.Domain.ColorCaptionsText QuickColors { get; }

    public abstract string Cut { get; }

    public abstract string Copy { get; }

    public abstract string Paste { get; }

    public abstract string Cancel { get; }

    public abstract string Reset { get; }

    public abstract string Modified { get; }

    public abstract string Empty { get; }

    public abstract string On { get; }

    public abstract string Off { get; }

    public abstract string None { get; }

    public abstract string Choose { get; }

    public abstract string Browse { get; }

    /// <summary>Why Browse opens nothing.</summary>
    public abstract string NoFileDialog { get; }

    public abstract string DrawingColors { get; }

    public abstract string Hex { get; }

    public abstract string HexPlaceholder { get; }

    public abstract string ColorProblem { get; }

    public abstract string EmptyColorHelp { get; }

    public abstract string Lightness { get; }

    public abstract string Chroma { get; }

    public abstract string Hue { get; }

    /// <summary>The colour wheel's accessible name.</summary>
    public abstract string HueAndChroma { get; }

    public abstract string FontUnavailable { get; }

    public abstract string FontCatalogUnavailable { get; }

    public abstract string MoveUp { get; }

    public abstract string MoveDown { get; }

    public abstract string Remove { get; }

    public abstract string ScrollLineUp { get; }

    public abstract string ScrollLineDown { get; }

    public abstract string ScrollPageUp { get; }

    public abstract string ScrollPageDown { get; }

    public abstract string ScrollPosition { get; }

    public abstract IReadOnlyDictionary<string, string> Colors { get; }

    public abstract string ResetQuestion( int count );

    public abstract string ResetSetting( string label );

    public abstract string DefaultValue( string value );

    public abstract string BrowseFor( string label );

    public abstract string ColorAsHex( string label );

    public abstract string NoColor( string label );

    public abstract string MoveItem( string label, bool up );

    public abstract string RemoveItem( string label );

    public abstract string List( IEnumerable<string> items );

    /// <summary>A control's accessible name with what tells it apart, such as its row or its value; the label alone when there is nothing to add.</summary>
    public abstract string Named( string label, string detail );

    /// <summary>The accessible name of the choice that is in effect, where the eye sees it from a border.</summary>
    public abstract string Chosen( string label );

    public abstract string NumberWithUnit( string value, string? unit );

    /// <summary>OKLCH lightness from 0 to 1 as a whole percentage, such as "62%".</summary>
    public abstract string LightnessValue( double lightness );

    /// <summary>OKLCH chroma to three decimals, such as "0.193".</summary>
    public abstract string ChromaValue( double chroma );

    /// <summary>A hue in whole degrees, such as "258°".</summary>
    public abstract string HueValue( double hue );
}

public sealed partial class EnglishControlsText : ControlsText
{
    private readonly string _resetOne;

    private readonly string _resetMany;

    private readonly string _resetSetting;

    private readonly string _defaultValue;

    private readonly string _browseFor;

    private readonly string _colorAsHex;

    private readonly string _noColor;

    private readonly string _moveUp;

    private readonly string _moveDown;

    private readonly string _removeItem;

    private readonly string _listSeparator;

    private readonly string _named;

    private readonly string _chosen;

    private readonly string _numberWithUnit;

    private readonly string _percent;

    private readonly string _chroma;

    private readonly string _degrees;

    public EnglishControlsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        InitializeRowMenu( transform );
        QuickColors = new SharpMarker.Domain.EnglishColorCaptionsText( transform );
        Cut = transform( "Cut" );
        Copy = transform( "Copy" );
        Paste = transform( "Paste" );
        Cancel = transform( "Cancel" );
        Reset = transform( "Reset" );
        Modified = transform( "Modified" );
        Empty = transform( "empty" );
        On = transform( "On" );
        Off = transform( "Off" );
        None = transform( "None" );
        Choose = transform( "Choose…" );
        Browse = transform( "Browse…" );
        NoFileDialog = transform( "This desktop has no file dialog. Type the path instead." );
        DrawingColors = transform( "Drawing colours" );
        Hex = transform( "Hex" );
        HexPlaceholder = transform( "#rrggbb" );
        ColorProblem = transform( "Use #rrggbb or #rrggbbaa." );
        EmptyColorHelp = transform( "Nothing leaves the setting empty." );
        Lightness = transform( "Lightness" );
        Chroma = transform( "Chroma" );
        Hue = transform( "Hue" );
        HueAndChroma = transform( "Hue and chroma" );
        FontUnavailable = transform( "Font unavailable on this machine; a fallback is used." );
        FontCatalogUnavailable = transform( "Installed fonts could not be loaded; typed names are kept." );
        MoveUp = transform( "Move up" );
        MoveDown = transform( "Move down" );
        Remove = transform( "Remove" );
        ScrollLineUp = transform( "Line up" );
        ScrollLineDown = transform( "Line down" );
        ScrollPageUp = transform( "Page up" );
        ScrollPageDown = transform( "Page down" );
        ScrollPosition = transform( "Position" );
        _resetOne = transform( "Reset {0} setting?" );
        _resetMany = transform( "Reset {0} settings?" );
        _resetSetting = transform( "Reset {0} to default" );
        _defaultValue = transform( "Reset to default: {0}" );
        _browseFor = transform( "Browse for {0}" );
        _colorAsHex = transform( "{0} as hex" );
        _noColor = transform( "No {0}" );
        _moveUp = transform( "Move {0} up" );
        _moveDown = transform( "Move {0} down" );
        _removeItem = transform( "Remove {0}" );
        _listSeparator = transform( ", " );
        _named = transform( "{0}, {1}" );
        _chosen = transform( "{0}, chosen" );
        _numberWithUnit = transform( "{0} {1}" );
        _percent = transform( "{0}%" );
        _chroma = transform( "{0:0.000}" );
        _degrees = transform( "{0}°" );
        Colors = ColorCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ), StringComparer.Ordinal );
    }

    internal override SharpMarker.Domain.ColorCaptionsText QuickColors { get; }

    public override string Cut { get; }

    public override string Copy { get; }

    public override string Paste { get; }

    public override string Cancel { get; }

    public override string Reset { get; }

    public override string Modified { get; }

    public override string Empty { get; }

    public override string On { get; }

    public override string Off { get; }

    public override string None { get; }

    public override string Choose { get; }

    public override string Browse { get; }

    public override string NoFileDialog { get; }

    public override string DrawingColors { get; }

    public override string Hex { get; }

    public override string HexPlaceholder { get; }

    public override string ColorProblem { get; }

    public override string EmptyColorHelp { get; }

    public override string Lightness { get; }

    public override string Chroma { get; }

    public override string Hue { get; }

    public override string HueAndChroma { get; }

    public override string FontUnavailable { get; }

    public override string FontCatalogUnavailable { get; }

    public override string MoveUp { get; }

    public override string MoveDown { get; }

    public override string Remove { get; }

    public override string ScrollLineUp { get; }

    public override string ScrollLineDown { get; }

    public override string ScrollPageUp { get; }

    public override string ScrollPageDown { get; }

    public override string ScrollPosition { get; }

    public override IReadOnlyDictionary<string, string> Colors { get; }

    public override string ResetQuestion( int count ) => string.Format( CultureInfo.InvariantCulture, count == 1 ? _resetOne : _resetMany, count );

    public override string ResetSetting( string label ) => string.Format( CultureInfo.InvariantCulture, _resetSetting, label );

    public override string DefaultValue( string value ) => string.Format( CultureInfo.InvariantCulture, _defaultValue, value );

    public override string BrowseFor( string label ) => string.Format( CultureInfo.InvariantCulture, _browseFor, label.ToLowerInvariant( ) );

    public override string ColorAsHex( string label ) => string.Format( CultureInfo.InvariantCulture, _colorAsHex, label );

    public override string NoColor( string label ) => string.Format( CultureInfo.InvariantCulture, _noColor, label.ToLowerInvariant( ) );

    public override string MoveItem( string label, bool up ) => string.Format( CultureInfo.InvariantCulture, up ? _moveUp : _moveDown, label );

    public override string RemoveItem( string label ) => string.Format( CultureInfo.InvariantCulture, _removeItem, label );

    public override string List( IEnumerable<string> items ) => string.Join( _listSeparator, items );

    public override string Named( string label, string detail ) =>
        string.IsNullOrWhiteSpace( detail ) ? label : string.Format( CultureInfo.InvariantCulture, _named, label, detail );

    public override string Chosen( string label ) => string.Format( CultureInfo.InvariantCulture, _chosen, label );

    public override string NumberWithUnit( string value, string? unit ) =>
        unit is null ? value : string.Format( CultureInfo.InvariantCulture, _numberWithUnit, value, unit );

    public override string LightnessValue( double lightness ) =>
        string.Format( CultureInfo.InvariantCulture, _percent, OklchReadouts.Percent( lightness ) );

    public override string ChromaValue( double chroma ) => string.Format( CultureInfo.InvariantCulture, _chroma, chroma );

    public override string HueValue( double hue ) =>
        string.Format( CultureInfo.InvariantCulture, _degrees, OklchReadouts.Degrees( hue ) );

    private static readonly IReadOnlyDictionary<string, string> ColorCaptions = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        ["red"] = "Red",
        ["green"] = "Green",
        ["blue"] = "Blue",
        ["yellow"] = "Yellow",
        ["orange"] = "Orange",
        ["pink"] = "Pink",
        ["purple"] = "Purple",
        ["cyan"] = "Cyan",
        ["white"] = "White",
        ["black"] = "Black"
    };
}
