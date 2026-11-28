namespace SharpMarker.Domain;

/// <summary>
/// A colour in OKLab: perceptual lightness <see cref="L"/> from 0 (black) to 1 (white), and the opponent axes <see cref="A"/> (green to
/// red) and <see cref="B"/> (blue to yellow). Equal steps look about equally different, so lightness compares across hues.
/// </summary>
/// <remarks>The matrices are Björn Ottosson's, from "A perceptual color space for image processing" (2020), for linear sRGB.</remarks>
public readonly record struct Oklab( double L, double A, double B )
{
    public static Oklab FromLinear( LinearRgb color )
    {
        var l = Math.Cbrt( 0.4122214708 * color.R + 0.5363325363 * color.G + 0.0514459929 * color.B );
        var m = Math.Cbrt( 0.2119034982 * color.R + 0.6806995451 * color.G + 0.1073969566 * color.B );
        var s = Math.Cbrt( 0.0883024619 * color.R + 0.2817188376 * color.G + 0.6299787005 * color.B );

        return new( 0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s, 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s );
    }

    public static Oklab FromRgba( Rgba color ) => FromLinear( LinearRgb.FromRgba( color ) );

    public LinearRgb ToLinear( )
    {
        var l = Cube( L + 0.3963377774 * A + 0.2158037573 * B );
        var m = Cube( L - 0.1055613458 * A - 0.0638541728 * B );
        var s = Cube( L - 0.0894841775 * A - 1.2914855480 * B );

        return new( 4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s, -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
            -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s );
    }

    private static double Cube( double value ) => value * value * value;
}
