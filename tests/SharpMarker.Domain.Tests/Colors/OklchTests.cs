using SharpMarker.Domain;

namespace SharpMarker.Domain.Tests;

/// <summary>OKLCH against published reference values, round trips through 8-bit sRGB, the gamut test and chroma clamping.</summary>
public sealed class OklchTests
{
    private const int Precision = 4;

    /// <summary>How far the most chroma may pass a primary's: the gamut tolerance lets a channel stray by a thousandth.</summary>
    private const double ChromaTolerance = 1e-3;

    /// <summary>Reference values from Björn Ottosson's OKLab and the CSS Color 4 examples, to four decimals.</summary>
    [Theory]
    [InlineData( 255, 0, 0, 0.62796, 0.25768, 29.2339 )]
    [InlineData( 0, 255, 0, 0.86644, 0.29483, 142.4953 )]
    [InlineData( 0, 0, 255, 0.45201, 0.31321, 264.0520 )]
    [InlineData( 255, 255, 0, 0.96798, 0.21101, 109.7692 )]
    [InlineData( 255, 0, 255, 0.70167, 0.32249, 328.3634 )]
    public void PrimariesMatchPublishedValues( byte red, byte green, byte blue, double lightness, double chroma, double hue )
    {
        var shade = Oklch.FromRgba( new( red, green, blue ) );

        Assert.Equal( lightness, shade.Lightness, Precision );
        Assert.Equal( chroma, shade.Chroma, Precision );
        Assert.Equal( hue, shade.Hue, 2 );
    }

    [Fact]
    public void WhiteAndBlackAreGreysAtTheEnds( )
    {
        var white = Oklch.FromRgba( new( 255, 255, 255 ) );
        var black = Oklch.FromRgba( new( 0, 0, 0 ) );

        Assert.Equal( 1, white.Lightness, Precision );
        Assert.Equal( 0, white.Chroma );
        Assert.Equal( 0, black.Lightness, Precision );
        Assert.Equal( 0, black.Chroma );
    }

    [Fact]
    public void AGreyKeepsTheHueItIsGiven( )
    {
        Assert.Equal( 216, Oklch.FromRgba( new( 128, 128, 128 ), 216 ).Hue );
        Assert.Equal( 216, Oklch.FromRgba( new( 0, 0, 0 ), 216 ).Hue );
        Assert.Equal( 29.23, Oklch.FromRgba( new( 255, 0, 0 ), 216 ).Hue, 2 );
    }

    [Fact]
    public void EveryEightBitGreyRoundTrips( )
    {
        for ( var level = 0; level <= byte.MaxValue; level++ )
        {
            var grey = new Rgba( ( byte ) level, ( byte ) level, ( byte ) level );

            Assert.Equal( grey, Oklch.FromRgba( grey ).ToRgba( ) );
        }
    }

    [Fact]
    public void ASampleGridOfColoursRoundTripsWithItsAlpha( )
    {
        for ( var red = 0; red <= byte.MaxValue; red += 15 )
        {
            for ( var green = 0; green <= byte.MaxValue; green += 15 )
            {
                for ( var blue = 0; blue <= byte.MaxValue; blue += 15 )
                {
                    var color = new Rgba( ( byte ) red, ( byte ) green, ( byte ) blue, ( byte ) (red ^ blue) );

                    Assert.Equal( color, Oklch.FromRgba( color ).ToRgba( color.A ) );
                }
            }
        }
    }

    [Fact]
    public void ColoursFromEightBitSourcesAreInsideTheGamut( )
    {
        Assert.True( Oklch.FromRgba( new( 255, 0, 255 ) ).IsInGamut );
        Assert.True( Oklch.FromRgba( new( 0, 0, 0 ) ).IsInGamut );
        Assert.True( Oklch.FromRgba( new( 255, 255, 255 ) ).IsInGamut );
        Assert.False( new Oklch( 0.6, 0.4, 30 ).IsInGamut );
        Assert.False( new Oklch( 1.2, 0, 30 ).IsInGamut );
    }

    [Theory]
    [InlineData( 0.62796, 29.2339, 0.25768 )]
    [InlineData( 0.45201, 264.052, 0.31321 )]
    [InlineData( 0.70167, 328.3634, 0.32249 )]
    public void TheMostChromaAtAPrimaryIsThePrimary( double lightness, double hue, double chroma )
    {
        Assert.InRange( Oklch.MaximumChroma( lightness, hue ), chroma - ChromaTolerance, chroma + ChromaTolerance );
    }

    [Theory]
    [InlineData( 0, 30 )]
    [InlineData( 1, 200 )]
    [InlineData( -0.1, 90 )]
    public void BlackAndWhiteHaveNoChroma( double lightness, double hue ) => Assert.Equal( 0, Oklch.MaximumChroma( lightness, hue ) );

    [Fact]
    public void AShadeOutsideTheGamutGivesUpChromaAloneToTheEdge( )
    {
        var vivid = new Oklch( 0.7, 0.4, 150 );

        var inside = vivid.InGamut( );

        Assert.Equal( 0.7, inside.Lightness );
        Assert.Equal( 150, inside.Hue );
        Assert.True( inside.IsInGamut );
        Assert.False( new Oklch( 0.7, inside.Chroma + 0.002, 150 ).IsInGamut );
        Assert.Equal( inside.ToRgba( ), vivid.ToRgba( ) );
    }

    [Fact]
    public void AShadeInsideTheGamutIsKeptAsItIs( )
    {
        var shade = new Oklch( 0.6, 0.05, 200 );

        Assert.Equal( shade, shade.InGamut( ) );
    }

    [Fact]
    public void HuesWrapIntoOneTurn( )
    {
        Assert.Equal( 350, Oklch.NormalizedHue( -10 ) );
        Assert.Equal( 0, Oklch.NormalizedHue( 360 ) );
        Assert.Equal( 30, Oklch.NormalizedHue( 750 ) );
    }

    [Fact]
    public void LinearLightRoundTripsEveryEightBitChannel( )
    {
        for ( var level = 0; level <= byte.MaxValue; level++ )
        {
            Assert.Equal( level, LinearRgb.Encode( LinearRgb.Decode( ( byte ) level ) ) );
        }
    }
}
