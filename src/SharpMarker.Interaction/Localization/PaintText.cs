using SharpMarker.Domain;
using SharpMarker.Interaction.Names;

namespace SharpMarker.Interaction.Localization;

/// <summary>Finished labels and numeric readouts carried to painters in visual payloads.</summary>
public abstract partial class PaintText
{
    public abstract string Mixed { get; }

    public abstract string None { get; }

    public abstract string EntryHint { get; }

    public abstract string PixelUnit { get; }

    public string UnitCaption( string unit ) => unit == SliderUnitNames.Pixels ? PixelUnit : unit;

    public abstract string PenFeel { get; }

    public abstract string Color { get; }

    public abstract string Original { get; }

    public abstract string Preview { get; }

    public abstract string FontSample { get; }

    public abstract string SliderValue( float value, string unit, bool inline );

    public abstract string ColorValue( Rgba? value, bool mixed );
}

public sealed partial class EnglishPaintText : PaintText
{
    private readonly string _pixels;

    private readonly string _inlinePixels;

    public EnglishPaintText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _boxSize = transform( "{0} × {1}" );
        _length = transform( "{0} px" );
        Mixed = transform( "Mixed" );
        None = transform( "None" );
        EntryHint = transform( "Enter apply · Esc cancel" );
        PixelUnit = transform( "px" );
        PenFeel = transform( "Pen feel" );
        Color = transform( "Colour" );
        Original = transform( "Original" );
        Preview = transform( "Preview" );
        FontSample = transform( "Aa Bb 0123" );
        _pixels = transform( "{0:0.##}px" );
        _inlinePixels = transform( "{0:0.##} px" );
    }

    public override string Mixed { get; }

    public override string None { get; }

    public override string EntryHint { get; }

    public override string PixelUnit { get; }

    public override string PenFeel { get; }

    public override string Color { get; }

    public override string Original { get; }

    public override string Preview { get; }

    public override string FontSample { get; }

    public override string SliderValue( float value, string unit, bool inline )
    {
        if ( unit == SliderUnitNames.Pixels )
        {
            return string.Format( System.Globalization.CultureInfo.InvariantCulture, inline ? _inlinePixels : _pixels, value );
        }

        return value.ToString( ValueFormats.TwoDecimals, System.Globalization.CultureInfo.InvariantCulture ) + unit;
    }

    public override string ColorValue( Rgba? value, bool mixed )
    {
        if ( mixed )
        {
            return Mixed;
        }

        return value is { } color ? color.ToHex( ) : None;
    }
}
