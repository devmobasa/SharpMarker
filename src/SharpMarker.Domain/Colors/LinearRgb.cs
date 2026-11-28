namespace SharpMarker.Domain;

/// <summary>
/// Linear-light sRGB: each channel is light intensity before the sRGB transfer curve, from 0 to 1 inside the gamut. Values outside 0 to 1
/// name a colour sRGB cannot show.
/// </summary>
/// <remarks>The transfer curve is sRGB's (IEC 61966-2-1), with its linear segment near black.</remarks>
public readonly record struct LinearRgb( double R, double G, double B )
{
    /// <summary>
    /// How far a channel may stray outside 0 to 1 and still count as inside the gamut. OKLab's matrices do not follow the sRGB cube's faces
    /// exactly: near the blue primary a ray of one lightness and hue leaves the cube by up to 7e-4 and comes back, so a smaller tolerance
    /// would cut a sliver out of the blue region. Encoding clips the excess.
    /// </summary>
    public const double GamutTolerance = 1e-3;

    private const double EncodedKnee = 0.04045;

    private const double LinearKnee = 0.0031308;

    private const double LinearSlope = 12.92;

    private const double CurveOffset = 0.055;

    private const double CurveScale = 1.055;

    private const double CurveExponent = 2.4;

    private const double ChannelMaximum = 255;

    /// <summary>Whether sRGB can show this colour.</summary>
    public bool IsInGamut => IsChannelInGamut( R ) && IsChannelInGamut( G ) && IsChannelInGamut( B );

    public static LinearRgb FromRgba( Rgba color ) => new( Decode( color.R ), Decode( color.G ), Decode( color.B ) );

    /// <summary>The nearest 8-bit colour, each channel clipped into the gamut, with this alpha.</summary>
    public Rgba ToRgba( byte alpha = byte.MaxValue ) => new( Encode( R ), Encode( G ), Encode( B ), alpha );

    /// <summary>An 8-bit sRGB channel as linear light.</summary>
    public static double Decode( byte channel )
    {
        var value = channel / ChannelMaximum;
        if ( value <= EncodedKnee )
        {
            return value / LinearSlope;
        }

        return Math.Pow( (value + CurveOffset) / CurveScale, CurveExponent );
    }

    /// <summary>Linear light as an 8-bit sRGB channel, clipped to 0 to 1 first.</summary>
    public static byte Encode( double linear )
    {
        var value = Gamma( Math.Clamp( linear, 0, 1 ) );

        return ( byte ) Math.Round( value * ChannelMaximum );
    }

    /// <summary>Linear light from 0 to 1 on the sRGB transfer curve, from 0 to 1.</summary>
    public static double Gamma( double linear )
    {
        if ( linear <= LinearKnee )
        {
            return linear * LinearSlope;
        }

        return CurveScale * Math.Pow( linear, 1 / CurveExponent ) - CurveOffset;
    }

    private static bool IsChannelInGamut( double channel ) => channel is >= -GamutTolerance and <= 1 + GamutTolerance;
}
