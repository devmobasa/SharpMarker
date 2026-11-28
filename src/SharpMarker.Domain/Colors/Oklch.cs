namespace SharpMarker.Domain;

/// <summary>
/// A colour as OKLCH: OKLab's lightness, its chroma (distance from grey) and its hue in degrees from 0 up to 360, measured from OKLab's +a
/// axis towards +b. A shade may lie outside sRGB; <see cref="InGamut"/> brings it inside by giving up chroma alone.
/// </summary>
public readonly record struct Oklch( double Lightness, double Chroma, double Hue )
{
    /// <summary>Below this chroma a colour is a grey, whose hue means nothing; a grey keeps the hue it is given.</summary>
    public const double GreyChroma = 1e-4;

    /// <summary>More chroma than any sRGB colour has: sRGB's most vivid colour, magenta, reaches about 0.3225.</summary>
    public const double SearchChroma = 0.5;

    public const double FullTurnDegrees = 360;

    /// <summary>Halving steps that find the most chroma sRGB shows, to about a hundred-millionth.</summary>
    private const int ChromaSearchSteps = 32;

    /// <summary>
    /// A colour as OKLCH. A grey has no hue of its own, so it takes <paramref name="greyHue"/>: a picker dragged to grey and back keeps
    /// the hue it had.
    /// </summary>
    public static Oklch FromRgba( Rgba color, double greyHue = 0 ) => FromOklab( Oklab.FromRgba( color ), greyHue );

    public static Oklch FromOklab( Oklab lab, double greyHue = 0 )
    {
        var chroma = Math.Sqrt( lab.A * lab.A + lab.B * lab.B );
        if ( chroma < GreyChroma )
        {
            return new( lab.L, 0, NormalizedHue( greyHue ) );
        }

        return new( lab.L, chroma, NormalizedHue( double.RadiansToDegrees( Math.Atan2( lab.B, lab.A ) ) ) );
    }

    public Oklab ToOklab( )
    {
        var radians = double.DegreesToRadians( Hue );

        return new( Lightness, Chroma * Math.Cos( radians ), Chroma * Math.Sin( radians ) );
    }

    /// <summary>Whether sRGB can show this shade as it is.</summary>
    public bool IsInGamut => Lightness is >= 0 and <= 1 && ToOklab( )
        .ToLinear( ).IsInGamut;

    /// <summary>
    /// This shade as sRGB can show it: lightness within 0 to 1, the hue kept, and the chroma reduced to the most sRGB shows at that lightness
    /// and hue. A shade already inside is returned as it is.
    /// </summary>
    public Oklch InGamut( )
    {
        if ( IsInGamut )
        {
            return this;
        }

        var lightness = Math.Clamp( Lightness, 0, 1 );

        return new( lightness, Math.Min( Math.Max( Chroma, 0 ), MaximumChroma( lightness, Hue ) ), Hue );
    }

    /// <summary>The nearest 8-bit colour to this shade brought inside sRGB, with this alpha.</summary>
    public Rgba ToRgba( byte alpha = byte.MaxValue ) => InGamut( )
        .ToOklab( )
        .ToLinear( )
        .ToRgba( alpha );

    /// <summary>The most chroma sRGB shows at this lightness and hue; none at black, white or beyond.</summary>
    public static double MaximumChroma( double lightness, double hue )
    {
        if ( lightness is <= 0 or >= 1 )
        {
            return 0;
        }

        var inside = 0.0;
        var outside = SearchChroma;
        for ( var step = 0; step < ChromaSearchSteps; step++ )
        {
            var middle = (inside + outside) / 2;
            if ( new Oklch( lightness, middle, hue ).IsInGamut )
            {
                inside = middle;
            }
            else
            {
                outside = middle;
            }
        }

        return inside;
    }

    /// <summary>A hue in degrees brought into 0 up to 360.</summary>
    public static double NormalizedHue( double degrees )
    {
        var hue = degrees % FullTurnDegrees;
        if ( hue < 0 )
        {
            hue += FullTurnDegrees;
        }

        return hue;
    }
}
