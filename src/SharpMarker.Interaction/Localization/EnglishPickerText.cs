using System.Globalization;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Localization;

public sealed class EnglishPickerText : PickerText
{
    private readonly string _fillColor;

    private readonly string _fillColorSingle;

    private readonly string _outlineColor;

    private readonly string _outlineColorSingle;

    private readonly string _quickColor;

    private readonly string _percent;

    private readonly string _chroma;

    private readonly string _degrees;

    private readonly string _hardToSeeOn;

    public EnglishPickerText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        CloseTheColorPickerFirst = transform( "Close the colour picker first" );
        PenColor = transform( "Pen colour" );
        TextColor = transform( "Text colour" );
        NoteColor = transform( "Note colour" );
        BoardColor = transform( "Board colour" );
        _fillColor = transform( "Fill · {0} shapes" );
        _fillColorSingle = transform( "Fill · 1 shape" );
        _outlineColor = transform( "Outline · {0} shapes" );
        _outlineColorSingle = transform( "Outline · 1 shape" );
        _quickColor = transform( "Quick colour {0} · {1}" );
        Copy = transform( "Copy" );
        Paste = transform( "Paste" );
        Pick = transform( "Pick" );
        Revert = transform( "Revert" );
        Default = transform( "Default" );
        Done = transform( "Done" );
        NoRecentColors = transform( "No recent colours" );
        Lightness = transform( "Lightness" );
        Chroma = transform( "Chroma" );
        Hue = transform( "Hue" );
        Alpha = transform( "Opacity" );
        MakeReadable = transform( "Make readable" );
        _percent = transform( "{0}%" );
        _chroma = transform( "{0:0.000}" );
        _degrees = transform( "{0}°" );
        _hardToSeeOn = transform( "Hard to see on {0}" );
    }

    public override string CloseTheColorPickerFirst { get; }

    public override string PenColor { get; }

    public override string TextColor { get; }

    public override string NoteColor { get; }

    public override string BoardColor { get; }

    public override string FillColor( int count ) => count == 1 ? _fillColorSingle : string.Format( CultureInfo.InvariantCulture, _fillColor, count );

    public override string OutlineColor( int count ) => count == 1 ? _outlineColorSingle : string.Format( CultureInfo.InvariantCulture, _outlineColor, count );

    public override string QuickColor( int slot, string key ) => string.Format( CultureInfo.InvariantCulture, _quickColor, slot, key );

    public override string Copy { get; }

    public override string Paste { get; }

    public override string Pick { get; }

    public override string Revert { get; }

    public override string Default { get; }

    public override string Done { get; }

    public override string NoRecentColors { get; }

    public override string Lightness { get; }

    public override string Chroma { get; }

    public override string Hue { get; }

    public override string Alpha { get; }

    public override string MakeReadable { get; }

    public override string LightnessValue( double lightness ) =>
        string.Format( CultureInfo.InvariantCulture, _percent, OklchReadouts.Percent( lightness ) );

    public override string ChromaValue( double chroma ) => string.Format( CultureInfo.InvariantCulture, _chroma, chroma );

    public override string HueValue( double hue ) =>
        string.Format( CultureInfo.InvariantCulture, _degrees, OklchReadouts.Degrees( hue ) );

    public override string AlphaValue( double alpha ) => string.Format( CultureInfo.InvariantCulture, _percent, OklchReadouts.Percent( alpha ) );

    public override string HardToSeeOn( string board ) => string.Format( CultureInfo.InvariantCulture, _hardToSeeOn, board );
}
