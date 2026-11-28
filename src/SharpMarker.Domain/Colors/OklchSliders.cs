namespace SharpMarker.Domain;

/// <summary>A colour picker's three OKLCH sliders.</summary>
public enum OklchChannel
{
    Lightness,

    Chroma,

    Hue
}

/// <summary>
/// What a colour picker's Lightness, Chroma and Hue sliders set and what their tracks show. A slider's value is a fraction of its track:
/// lightness from black to white, chroma from grey to the wheel's rim, and hue once around the wheel. Each track is painted with the
/// colours its slider would make, inside sRGB.
/// </summary>
public static class OklchSliders
{
    /// <summary>The chroma at the chroma slider's right end, the wheel's rim.</summary>
    public const double ChromaRange = ChromaWheel.RimChroma;

    /// <summary>The least chroma the hue track shows its hues at, so a grey's hue track still shows where each hue lies.</summary>
    public const double HueTrackChroma = 0.12;

    /// <summary>Where a shade's value sits on a slider's track, from 0 to 1.</summary>
    public static double Fraction( Oklch shade, OklchChannel channel ) => channel switch
    {
        OklchChannel.Lightness => Math.Clamp( shade.Lightness, 0, 1 ),
        OklchChannel.Chroma => Math.Clamp( shade.Chroma / ChromaRange, 0, 1 ),
        _ => Math.Clamp( shade.Hue / Oklch.FullTurnDegrees, 0, 1 )
    };

    /// <summary>
    /// The shade a slider sets at a fraction of its track. A chroma beyond what sRGB shows at the shade's lightness and hue snaps to the
    /// most it shows. Lightness and hue keep the chroma asked for, which the colour shown gives up only as far as sRGB needs, so moving
    /// lightness out and back returns the colour it left.
    /// </summary>
    public static Oklch At( Oklch shade, OklchChannel channel, double fraction )
    {
        var value = Math.Clamp( fraction, 0, 1 );

        return channel switch
        {
            OklchChannel.Lightness => shade with { Lightness = value },
            OklchChannel.Chroma => shade with { Chroma = Math.Min( value * ChromaRange, Oklch.MaximumChroma( shade.Lightness, shade.Hue ) ) },
            _ => shade with { Hue = Oklch.NormalizedHue( value * Oklch.FullTurnDegrees ) }
        };
    }

    /// <summary>The colour a slider's track shows at a fraction: what the slider would make there, brought inside sRGB.</summary>
    public static Rgba TrackColor( Oklch shade, OklchChannel channel, double fraction )
    {
        var value = Math.Clamp( fraction, 0, 1 );
        var stop = channel switch
        {
            OklchChannel.Lightness => shade with { Lightness = value },
            OklchChannel.Chroma => shade with { Chroma = value * ChromaRange },
            _ => new( shade.Lightness, Math.Max( shade.Chroma, HueTrackChroma ), value * Oklch.FullTurnDegrees )
        };

        return stop.ToRgba( );
    }

    /// <summary>The share of the chroma track sRGB reaches at the shade's lightness and hue; beyond it the track is cut away.</summary>
    public static double ChromaReach( Oklch shade ) => Math.Clamp( Oklch.MaximumChroma( shade.Lightness, shade.Hue ) / ChromaRange, 0, 1 );
}

/// <summary>How a colour picker rounds its read-outs, the same in every language and in both pickers.</summary>
public static class OklchReadouts
{
    private const double Percentage = 100;

    /// <summary>A fraction from 0 to 1, such as lightness or alpha, as a whole percentage.</summary>
    public static int Percent( double fraction ) => ( int ) Math.Round( Math.Clamp( fraction, 0, 1 ) * Percentage );

    /// <summary>A hue as whole degrees, a full turn shown as 0.</summary>
    public static int Degrees( double hue ) => ( int ) Math.Round( Oklch.NormalizedHue( hue ) ) % ( int ) Oklch.FullTurnDegrees;
}
