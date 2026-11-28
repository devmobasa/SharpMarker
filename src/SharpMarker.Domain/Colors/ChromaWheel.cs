namespace SharpMarker.Domain;

/// <summary>
/// The hue by chroma wheel of a colour picker at one lightness: hue runs around the rim, OKLab's red (+a) to the right and its yellow (+b)
/// up, and chroma grows from grey at the centre to <see cref="RimChroma"/> at the rim. Shades sRGB cannot show at that lightness are cut
/// away: they are painted faint, so the region that remains changes shape as the lightness changes.
/// </summary>
public static class ChromaWheel
{
    /// <summary>The chroma at the rim: a little more than sRGB's most vivid colour, so every colour sRGB shows lies inside the wheel.</summary>
    public const double RimChroma = 0.33;

    /// <summary>How strongly the cut-away shades still show, so the wheel keeps its round outline.</summary>
    public const double CutAwayOpacity = 0.2;

    /// <summary>
    /// The lightness steps a cache keeps one image for, half a percent each from black to white: finer than a whole-percent read-out, so
    /// the cut never lags what the slider says.
    /// </summary>
    public const int LightnessSteps = 200;

    /// <summary>Bytes per pixel of the BGRA images <see cref="Paint"/> writes.</summary>
    public const int BytesPerPixel = 4;

    /// <summary>Samples per pixel side for the cut's edge: four samples a pixel smooth it.</summary>
    private const int EdgeSamples = 2;

    /// <summary>Entries of the table that encodes linear light for the wheel, enough that neighbours differ by under one 8-bit step.</summary>
    private const int EncodingSteps = 4096;

    private const double ChannelMaximum = 255;

    private static readonly byte[] Encoding = EncodingTable( );

    /// <summary>The step of <see cref="LightnessSteps"/> nearest a lightness.</summary>
    public static int Step( double lightness ) => ( int ) Math.Round( Math.Clamp( lightness, 0, 1 ) * LightnessSteps );

    /// <summary>The lightness of a step.</summary>
    public static double StepLightness( int step ) => step / ( double ) LightnessSteps;

    /// <summary>
    /// The shade under an offset from the wheel's centre, at <paramref name="lightness"/>: an offset beyond the rim gives the rim's chroma.
    /// Screen offsets grow downwards, so up is +b. At the centre the hue is <paramref name="centreHue"/>.
    /// </summary>
    public static Oklch ShadeAt( Vector2 offset, float radius, double lightness, double centreHue )
    {
        var distance = Math.Sqrt( offset.X * ( double ) offset.X + offset.Y * ( double ) offset.Y );
        if ( radius <= 0 || distance <= 0 )
        {
            return new( lightness, 0, centreHue );
        }

        var chroma = Math.Min( distance / radius, 1 ) * RimChroma;
        var hue = Oklch.NormalizedHue( double.RadiansToDegrees( Math.Atan2( -offset.Y, offset.X ) ) );

        return new( lightness, chroma, hue );
    }

    /// <summary>Where a shade sits on a wheel of this radius, as an offset from the centre; chroma beyond the rim sits on the rim.</summary>
    public static Vector2 Offset( Oklch shade, float radius )
    {
        var reach = Math.Clamp( shade.Chroma / RimChroma, 0, 1 ) * radius;
        var radians = double.DegreesToRadians( shade.Hue );

        return new( ( float ) (Math.Cos( radians ) * reach), ( float ) (-Math.Sin( radians ) * reach) );
    }

    /// <summary>
    /// Paints the wheel at <paramref name="lightness"/> into a square image <paramref name="side"/> pixels wide: BGRA rows from the top,
    /// alpha premultiplied, transparent outside the disc. Shades sRGB shows are opaque, the cut-away ones faint, and both edges are smoothed.
    /// </summary>
    public static void Paint( Span<byte> bgra, int side, double lightness )
    {
        ArgumentOutOfRangeException.ThrowIfNegative( side );
        ArgumentOutOfRangeException.ThrowIfLessThan( bgra.Length, side * side * BytesPerPixel );

        var radius = side / 2.0;
        for ( var y = 0; y < side; y++ )
        {
            for ( var x = 0; x < side; x++ )
            {
                var pixel = bgra.Slice( (y * side + x) * BytesPerPixel, BytesPerPixel );
                PaintPixel( pixel, x + 0.5 - radius, y + 0.5 - radius, radius, lightness );
            }
        }
    }

    private static void PaintPixel( Span<byte> pixel, double x, double y, double radius, double lightness )
    {
        var disc = Math.Clamp( radius - Math.Sqrt( x * x + y * y ) + 0.5, 0, 1 );
        if ( disc <= 0 )
        {
            pixel.Clear( );

            return;
        }

        var inside = InsideShare( x, y, radius, lightness );
        var alpha = disc * (inside + (1 - inside) * CutAwayOpacity);
        var color = Shade( x, y, radius, lightness )
            .ToLinear( );

        pixel[0] = Premultiplied( color.B, alpha );
        pixel[1] = Premultiplied( color.G, alpha );
        pixel[2] = Premultiplied( color.R, alpha );
        pixel[3] = ( byte ) Math.Round( alpha * ChannelMaximum );
    }

    /// <summary>The share of a pixel's samples that sRGB shows, which smooths the cut's edge.</summary>
    private static double InsideShare( double x, double y, double radius, double lightness )
    {
        var inside = 0;
        var step = 1.0 / EdgeSamples;
        for ( var row = 0; row < EdgeSamples; row++ )
        {
            for ( var column = 0; column < EdgeSamples; column++ )
            {
                var sample = Shade( x + (column + 0.5) * step - 0.5, y + (row + 0.5) * step - 0.5, radius, lightness );
                if ( sample
                    .ToLinear( )
                    .IsInGamut )
                {
                    inside++;
                }
            }
        }

        return inside / ( double ) (EdgeSamples * EdgeSamples);
    }

    private static Oklab Shade( double x, double y, double radius, double lightness ) =>
        new( lightness, x / radius * RimChroma, -y / radius * RimChroma );

    private static byte Premultiplied( double linear, double alpha )
    {
        var index = ( int ) Math.Round( Math.Clamp( linear, 0, 1 ) * (EncodingSteps - 1) );

        return ( byte ) Math.Round( Encoding[index] * alpha );
    }

    private static byte[] EncodingTable( )
    {
        var table = new byte[EncodingSteps];
        for ( var index = 0; index < EncodingSteps; index++ )
        {
            table[index] = LinearRgb.Encode( index / ( double ) (EncodingSteps - 1) );
        }

        return table;
    }
}
