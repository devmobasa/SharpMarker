namespace Tessera.Tokens;

/// <summary>
/// The colour arithmetic tokens are authored and checked with: OKLCH to sRGB, compositing a translucent colour over a surface, and
/// the WCAG contrast ratio between two colours.
/// </summary>
public static class ColorMath
{
    private const double Degrees = 180;

    private const byte Opaque = 255;

    /// <summary>
    /// The sRGB colour of an OKLCH value: perceptual <paramref name="lightness"/> from 0 to 1, <paramref name="chroma"/> from 0 (grey)
    /// to about 0.37, and <paramref name="hue"/> in degrees. A colour outside sRGB is clipped per channel.
    /// </summary>
    public static ArgbColor Oklch( double lightness, double chroma, double hue, double alpha = 1 )
    {
        var radians = hue * Math.PI / Degrees;
        var a = chroma * Math.Cos( radians );
        var b = chroma * Math.Sin( radians );

        var l = Cube( lightness + 0.3963377774 * a + 0.2158037573 * b );
        var m = Cube( lightness - 0.1055613458 * a - 0.0638541728 * b );
        var s = Cube( lightness - 0.0894841775 * a - 1.2914855480 * b );

        var red = 4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s;
        var green = -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s;
        var blue = -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s;

        return ArgbColor.FromArgb( Channel( alpha ), Channel( Encode( red ) ), Channel( Encode( green ) ), Channel( Encode( blue ) ) );
    }

    /// <summary><paramref name="color"/> with its alpha replaced by <paramref name="alpha"/> from 0 to 1.</summary>
    public static ArgbColor WithAlpha( ArgbColor color, double alpha ) => ArgbColor.FromArgb( Channel( alpha ), color.R, color.G, color.B );

    /// <summary>The opaque colour that <paramref name="top"/> shows when it is painted over <paramref name="bottom"/>, blended in sRGB.</summary>
    public static ArgbColor Over( ArgbColor top, ArgbColor bottom )
    {
        var alpha = top.A / ( double ) Opaque;

        return ArgbColor.FromArgb( Opaque, Mix( top.R, bottom.R, alpha ), Mix( top.G, bottom.G, alpha ), Mix( top.B, bottom.B, alpha ) );
    }

    /// <summary>
    /// The WCAG 2 contrast ratio, from 1 to 21, of <paramref name="foreground"/> over <paramref name="background"/>. A translucent
    /// foreground is composited over the background first; the background is treated as opaque.
    /// </summary>
    public static double ContrastRatio( ArgbColor foreground, ArgbColor background )
    {
        var solid = ArgbColor.FromArgb( Opaque, background.R, background.G, background.B );
        var shown = Over( foreground, solid );
        var lighter = Math.Max( Luminance( shown ), Luminance( solid ) );
        var darker = Math.Min( Luminance( shown ), Luminance( solid ) );

        return (lighter + 0.05) / (darker + 0.05);
    }

    /// <summary>The WCAG relative luminance of an opaque colour, from 0 for black to 1 for white.</summary>
    public static double Luminance( ArgbColor color ) =>
        0.2126 * Decode( color.R / ( double ) Opaque ) + 0.7152 * Decode( color.G / ( double ) Opaque ) + 0.0722 * Decode( color.B / ( double ) Opaque );

    private static double Cube( double value ) => value * value * value;

    private static byte Mix( byte top, byte bottom, double alpha ) => Channel( (top * alpha + bottom * (1 - alpha)) / Opaque );

    private static byte Channel( double unit ) => ( byte ) Math.Round( Math.Clamp( unit, 0, 1 ) * Opaque );

    private static double Encode( double linear )
    {
        if ( linear <= 0.0031308 )
        {
            return 12.92 * linear;
        }

        return 1.055 * Math.Pow( linear, 1 / 2.4 ) - 0.055;
    }

    private static double Decode( double encoded )
    {
        if ( encoded <= 0.04045 )
        {
            return encoded / 12.92;
        }

        return Math.Pow( (encoded + 0.055) / 1.055, 2.4 );
    }
}
