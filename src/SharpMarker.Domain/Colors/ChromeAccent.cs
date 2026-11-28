namespace SharpMarker.Domain;

/// <summary>Accessible chrome roles from one opaque sRGB accent; all variants keep its OKLCH hue.</summary>
public readonly record struct ChromeAccent( Rgba Accent, Rgba Text, Rgba Pressed, Rgba Checked, Rgba Link )
{
    public const double MinimumContrast = 3;

    private const double LuminanceOffset = 0.05;

    private const double RedWeight = 0.2126;

    private const double GreenWeight = 0.7152;

    private const double BlueWeight = 0.0722;

    private const double DarkPressed = 0.4;

    private const double LightPressed = 0.84;

    private const double DarkChecked = 0.32;

    private const double LightChecked = 0.9;

    private const double DarkLink = 0.78;

    private const double LightLink = 0.48;

    private const double PlateChroma = 0.08;

    /// <summary>Text on an accent too light for white: the chrome's near-black.</summary>
    private static readonly Rgba DarkText = new( 16, 18, 22 );

    private static readonly Rgba LightText = new( 255, 255, 255 );

    public static ChromeAccent Derive( Rgba candidate, Rgba background, Rgba fallback, bool light )
    {
        var accent = candidate.A == byte.MaxValue && Contrast( candidate, background ) >= MinimumContrast ? candidate : fallback;
        var text = Contrast( LightText, accent ) >= Contrast( DarkText, accent ) ? LightText : DarkText;
        var shade = Oklch.FromRgba( accent );
        var pressed = Variant( shade, light ? LightPressed : DarkPressed, PlateChroma );
        var check = Variant( shade, light ? LightChecked : DarkChecked, PlateChroma );
        var link = Variant( shade, light ? LightLink : DarkLink, shade.Chroma );

        return new( accent, text, pressed, check, link );
    }

    public static double Contrast( Rgba first, Rgba second )
    {
        var one = Luminance( first );
        var two = Luminance( second );

        return (Math.Max( one, two ) + LuminanceOffset) / (Math.Min( one, two ) + LuminanceOffset);
    }

    private static Rgba Variant( Oklch shade, double lightness, double chroma )
    {
        var variant = new Oklch( lightness, Math.Min( shade.Chroma, chroma ), shade.Hue );

        return variant.ToRgba( );
    }

    private static double Luminance( Rgba color )
    {
        var linear = LinearRgb.FromRgba( color );

        return linear.R * RedWeight + linear.G * GreenWeight + linear.B * BlueWeight;
    }
}
