using System.Globalization;
using Avalonia.Media;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>Colours as the configuration reads them, through <see cref="HexColors"/>, and writes them: "#rrggbb" or "#rrggbbaa".</summary>
internal static class ColorText
{
    private const int ShortLength = 4;

    private const int RgbLength = 7;

    private const int ByteBits = 8;

    private const int GreenShift = 8;

    private const int RedShift = 16;

    private const int AlphaShift = 24;

    private const char Prefix = '#';

    private const string ByteFormat = "x2";

    /// <summary>A colour as "#rgb", "#rrggbb" or "#rrggbbaa", or none when the text is not one.</summary>
    internal static Color? Parse( string? hex )
    {
        var text = hex?.Trim( );
        if ( !HexColors.IsValid( text ) )
        {
            return null;
        }

        var full = text.Length == ShortLength ? Doubled( text ) : text;
        var value = uint.Parse( full.AsSpan( 1 ), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture );

        return full.Length == RgbLength ? Rgb( value ) : Rgba( value );
    }

    /// <summary>The colour as the configuration writes it: the alpha only when it is not opaque.</summary>
    internal static string Format( Color color )
    {
        var text = Prefix + Hex( color.R ) + Hex( color.G ) + Hex( color.B );

        return color.A == byte.MaxValue ? text : text + Hex( color.A );
    }

    /// <summary>"#rgb" written out as "#rrggbb".</summary>
    private static string Doubled( string text ) => new( [Prefix, text[1], text[1], text[2], text[2], text[3], text[3]] );

    private static string Hex( byte value ) => value.ToString( ByteFormat, CultureInfo.InvariantCulture );

    private static Color Rgb( uint value ) => Color.FromRgb( ( byte ) (value >> RedShift), ( byte ) (value >> GreenShift), ( byte ) value );

    private static Color Rgba( uint value ) =>
        Color.FromArgb( ( byte ) value, ( byte ) (value >> AlphaShift), ( byte ) (value >> RedShift), ( byte ) (value >> ByteBits) );
}
