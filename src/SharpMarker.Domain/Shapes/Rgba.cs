using System.Globalization;

namespace SharpMarker.Domain;

/// <summary>Straight alpha. HSV hue is in degrees, saturation and value are normalized.</summary>
public readonly record struct Rgba( byte R, byte G, byte B, byte A = 255 )
{
    /// <summary>The weights of red, green and blue in perceived brightness, in thousandths (ITU-R BT.601).</summary>
    private const int RedWeight = 299;

    private const int GreenWeight = 587;

    private const int BlueWeight = 114;

    /// <summary>The brightness of white: 255 for each channel, weighted in thousandths.</summary>
    public const int MaximumBrightness = 255_000;

    /// <summary>Half of white and a little more: a colour this bright or brighter takes black ink for contrast, a darker one white.</summary>
    private const int LightBrightness = 128_000;

    /// <summary>
    /// How bright the colour looks, from 0 for black to <see cref="MaximumBrightness"/> for white, its alpha aside. A method, not a property,
    /// so stored colours keep their four channels alone.
    /// </summary>
    public int Brightness( ) => R * RedWeight + G * GreenWeight + B * BlueWeight;

    /// <summary>Whether the colour is light enough that black, not white, contrasts with it: the one rule for every contrasting ink.</summary>
    public bool IsLight( ) => Brightness( ) >= LightBrightness;

    public (float Hue, float Saturation, float Value) ToHsv( )
    {
        var r = R / 255f;
        var g = G / 255f;
        var b = B / 255f;

        var max = Math.Max( r, Math.Max( g, b ) );
        var min = Math.Min( r, Math.Min( g, b ) );
        var delta = max - min;
        var hue = delta == 0 ? 0 : max == r ? 60 * (((g - b) / delta) % 6) : max == g ? 60 * ((b - r) / delta + 2) : 60 * ((r - g) / delta + 4);

        return (hue < 0 ? hue + 360 : hue, max == 0 ? 0 : delta / max, max);
    }

    public static Rgba FromHsv( float hue, float saturation, float value, byte alpha = 255 )
    {
        Coordinate.Finite( hue, nameof( hue ) );
        Coordinate.Finite( saturation, nameof( saturation ) );
        Coordinate.Finite( value, nameof( value ) );

        hue = ((hue % 360) + 360) % 360;
        saturation = Math.Clamp( saturation, 0, 1 );
        value = Math.Clamp( value, 0, 1 );

        var chroma = value * saturation;
        var x = chroma * (1 - MathF.Abs( (hue / 60) % 2 - 1 ));
        var m = value - chroma;

        var (r, g, b) = ( int ) (hue / 60) switch
        {
            0 => (chroma, x, 0f),
            1 => (x, chroma, 0f),
            2 => (0f, chroma, x),
            3 => (0f, x, chroma),
            4 => (x, 0f, chroma),
            _ => (chroma, 0f, x)
        };

        static byte Channel( float channel ) => ( byte ) Math.Clamp( MathF.Round( channel * 255 ), 0, 255 );

        return new Rgba( Channel( r + m ), Channel( g + m ), Channel( b + m ), alpha );
    }

    public string ToHex( ) => A == 255 ? $"#{R:X2}{G:X2}{B:X2}" : $"#{R:X2}{G:X2}{B:X2}{A:X2}";

    public static bool TryParseHex( string? text, out Rgba color )
    {
        color = default;
        var digits = text?.Trim( ) ?? "";

        if ( digits.StartsWith( '#' ) )
        {
            digits = digits[1..];
        }

        if ( digits.Length == 3 )
        {
            digits = string.Concat( digits.Select( digit => new string( digit, 2 ) ) );
        }

        if ( digits.Length is not (6 or 8) || !uint.TryParse( digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value ) )
        {
            return false;
        }

        color = digits.Length == 6
            ? new Rgba( ( byte ) (value >> 16), ( byte ) (value >> 8), ( byte ) value )
            : new Rgba( ( byte ) (value >> 24), ( byte ) (value >> 16), ( byte ) (value >> 8), ( byte ) value );

        return true;
    }
}
