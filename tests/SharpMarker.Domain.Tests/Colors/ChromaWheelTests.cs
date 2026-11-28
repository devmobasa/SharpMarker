using SharpMarker.Domain;

namespace SharpMarker.Domain.Tests;

/// <summary>The hue by chroma wheel's geometry, its image and the three sliders.</summary>
public sealed class ChromaWheelTests
{
    private const float Radius = 100;

    private const int Side = 64;

    [Fact]
    public void RedLiesRightYellowUpAndChromaGrowsOutwards( )
    {
        var right = ChromaWheel.ShadeAt( new( Radius, 0 ), Radius, 0.6, 0 );
        var up = ChromaWheel.ShadeAt( new( 0, -Radius / 2 ), Radius, 0.6, 0 );

        Assert.Equal( 0, right.Hue, 6 );
        Assert.Equal( ChromaWheel.RimChroma, right.Chroma, 6 );
        Assert.Equal( 90, up.Hue, 6 );
        Assert.Equal( ChromaWheel.RimChroma / 2, up.Chroma, 6 );
    }

    [Fact]
    public void BeyondTheRimIsTheRimAndTheCentreKeepsItsHue( )
    {
        Assert.Equal( ChromaWheel.RimChroma, ChromaWheel.ShadeAt( new( -3 * Radius, 0 ), Radius, 0.5, 0 ).Chroma, 6 );
        Assert.Equal( new Oklch( 0.5, 0, 216 ), ChromaWheel.ShadeAt( new( 0, 0 ), Radius, 0.5, 216 ) );
    }

    [Theory]
    [InlineData( 0.1, 30 )]
    [InlineData( 0.2, 200 )]
    [InlineData( 0.05, 300 )]
    public void AnOffsetLeadsBackToItsShade( double chroma, double hue )
    {
        var shade = new Oklch( 0.7, chroma, hue );

        var back = ChromaWheel.ShadeAt( ChromaWheel.Offset( shade, Radius ), Radius, 0.7, 0 );

        Assert.Equal( chroma, back.Chroma, 5 );
        Assert.Equal( hue, back.Hue, 3 );
    }

    [Fact]
    public void TheImageIsOpaqueWhereSrgbShowsTheShadeFaintBeyondAndClearOutsideTheDisc( )
    {
        var pixels = new byte[Side * Side * ChromaWheel.BytesPerPixel];

        ChromaWheel.Paint( pixels, Side, 0.7 );

        Assert.Equal( byte.MaxValue, Alpha( pixels, Side / 2, Side / 2 ) );
        Assert.Equal( 0, Alpha( pixels, 0, 0 ) );
        var faint = Alpha( pixels, Side - 3, Side / 2 - 12 );
        Assert.InRange( faint, 1, ( int ) Math.Ceiling( byte.MaxValue * ChromaWheel.CutAwayOpacity ) );
    }

    [Fact]
    public void TheCentrePixelIsTheGreyOfItsLightness( )
    {
        const int odd = Side + 1;
        var pixels = new byte[odd * odd * ChromaWheel.BytesPerPixel];

        ChromaWheel.Paint( pixels, odd, 0.6 );

        var grey = new Oklch( 0.6, 0, 0 ).ToRgba( );
        var centre = (odd / 2 * odd + odd / 2) * ChromaWheel.BytesPerPixel;
        Assert.InRange( pixels[centre], grey.B - 2, grey.B + 2 );
        Assert.InRange( pixels[centre + 1], grey.G - 2, grey.G + 2 );
        Assert.InRange( pixels[centre + 2], grey.R - 2, grey.R + 2 );
    }

    [Fact]
    public void TheCutChangesShapeWithLightness( )
    {
        var dark = new byte[Side * Side * ChromaWheel.BytesPerPixel];
        var mid = new byte[Side * Side * ChromaWheel.BytesPerPixel];

        ChromaWheel.Paint( dark, Side, 0.2 );
        ChromaWheel.Paint( mid, Side, 0.6 );

        Assert.True( Opaque( dark ) < Opaque( mid ), $"{Opaque( dark )} opaque pixels at 0.2, {Opaque( mid )} at 0.6" );
    }

    [Fact]
    public void TheChromaSliderSnapsToTheGamutAndTheOthersKeepTheChromaAskedFor( )
    {
        var shade = new Oklch( 0.7, 0.1, 150 );

        var vivid = OklchSliders.At( shade, OklchChannel.Chroma, 1 );
        var light = OklchSliders.At( shade, OklchChannel.Lightness, 0.98 );

        Assert.Equal( Oklch.MaximumChroma( 0.7, 150 ), vivid.Chroma, 9 );
        Assert.Equal( 0.1, light.Chroma );
        Assert.Equal( shade, OklchSliders.At( light, OklchChannel.Lightness, 0.7 ) );
        Assert.Equal( 180, OklchSliders.At( shade, OklchChannel.Hue, 0.5 ).Hue, 9 );
    }

    [Fact]
    public void TracksShowWhatTheirSlidersMake( )
    {
        var shade = new Oklch( 0.6, 0.15, 30 );

        Assert.Equal( new Rgba( 0, 0, 0 ), OklchSliders.TrackColor( shade, OklchChannel.Lightness, 0 ) );
        Assert.Equal( new Rgba( 255, 255, 255 ), OklchSliders.TrackColor( shade, OklchChannel.Lightness, 1 ) );
        Assert.Equal( new Oklch( 0.6, 0, 30 ).ToRgba( ), OklchSliders.TrackColor( shade, OklchChannel.Chroma, 0 ) );
        Assert.Equal( shade.ToRgba( ), OklchSliders.TrackColor( shade, OklchChannel.Hue, 30 / Oklch.FullTurnDegrees ) );
        Assert.InRange( OklchSliders.ChromaReach( shade ), 0.5, 1 );
        Assert.Equal( 0.5, OklchSliders.Fraction( new( 0.5, 0, 0 ), OklchChannel.Lightness ) );
    }

    [Fact]
    public void AGreysHueTrackStillShowsItsHues( )
    {
        var grey = new Oklch( 0.6, 0, 0 );

        Assert.NotEqual( OklchSliders.TrackColor( grey, OklchChannel.Hue, 0 ), OklchSliders.TrackColor( grey, OklchChannel.Hue, 0.5 ) );
    }

    private static int Alpha( byte[] pixels, int x, int y ) => pixels[(y * Side + x) * ChromaWheel.BytesPerPixel + 3];

    private static int Opaque( byte[] pixels )
    {
        var count = 0;
        for ( var index = 3; index < pixels.Length; index += ChromaWheel.BytesPerPixel )
        {
            if ( pixels[index] == byte.MaxValue )
            {
                count++;
            }
        }

        return count;
    }
}
