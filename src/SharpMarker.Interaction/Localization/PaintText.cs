using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;

namespace SharpMarker.Interaction.Localization;

/// <summary>Finished labels and numeric readouts carried to painters in visual payloads.</summary>
public sealed partial class PaintText
{
    public required string Mixed { get; init; }

    public required string None { get; init; }

    public required string EntryHint { get; init; }

    public required string PixelUnit { get; init; }

    public required string PenFeel { get; init; }

    public required string Color { get; init; }

    public required string Original { get; init; }

    public required string Preview { get; init; }

    public required string FontSample { get; init; }

    public required string PixelsFormat { get; init; }

    public required string BoxSizeFormat { get; init; }

    public required string LengthFormat { get; init; }

    public string UnitCaption( string unit ) => unit == SliderUnitNames.Pixels ? PixelUnit : unit;

    public string SliderValue( float value, string unit )
    {
        if ( unit == SliderUnitNames.Pixels )
        {
            return string.Format( CultureInfo.InvariantCulture, PixelsFormat, value );
        }

        return value.ToString( ValueFormats.TwoDecimals, CultureInfo.InvariantCulture ) + unit;
    }

    public string ColorValue( Rgba? value, bool mixed )
    {
        if ( mixed )
        {
            return Mixed;
        }

        return value is { } color ? color.ToHex( ) : None;
    }

    public string BoxSize( float width, float height ) =>
        string.Format( CultureInfo.InvariantCulture, BoxSizeFormat, width, height );

    public string Length( float length ) =>
        string.Format( CultureInfo.InvariantCulture, LengthFormat, length );

    public static PaintText English { get; } = new( )
    {
        BoxSizeFormat = "{0} × {1}",
        LengthFormat = "{0} px",
        Mixed = "Mixed",
        None = "None",
        EntryHint = "Enter Apply · Esc Cancel",
        PixelUnit = "px",
        PenFeel = "Pen feel",
        Color = "Colour",
        Original = "Original",
        Preview = "Preview",
        FontSample = "Aa Bb 0123",
        PixelsFormat = "{0:0.##} px"
    };

    public static PaintText SimplifiedChinese { get; } = new( )
    {
        BoxSizeFormat = "{0} × {1}",
        LengthFormat = "{0} 像素",
        Mixed = "混合",
        None = "无",
        EntryHint = "Enter 应用 · Esc 取消",
        PixelUnit = "像素",
        PenFeel = "笔感",
        Color = "颜色",
        Original = "原始",
        Preview = "预览",
        FontSample = "中文 Aa Bb 0123",
        PixelsFormat = "{0:0.##} px"
    };
}
