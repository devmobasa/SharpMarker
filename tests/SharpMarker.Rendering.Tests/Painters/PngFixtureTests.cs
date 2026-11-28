using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class PngFixtureTests
{
    [Fact]
    public void IndependentlyEncodedPixelsDecodeWithoutResampling( )
    {
        var bytes = ScenePngBuilder.Image( 2, 2, PngColor.Rgba,
            ( x, y ) => new SKColor( ( byte ) (x * 100), ( byte ) (y * 70), 30, ( byte ) (x == 0 ? 255 : 128) ) );

        using var image = SKBitmap.Decode( bytes );
        Assert.NotNull( image );
        Assert.Equal( 2, image.Width );
        Assert.Equal( 2, image.Height );
        Assert.Equal( new SKColor( 0, 0, 30, 255 ), image.GetPixel( 0, 0 ) );
        ScenePixels.Near( new SKColor( 100, 70, 30, 128 ), image.GetPixel( 1, 1 ) );
    }

    [Fact]
    public void PaddedFixtureHasExactLengthAndVariantChangesItsPixel( )
    {
        var first = ScenePngBuilder.Padded( 1024, 1 );
        var second = ScenePngBuilder.Padded( 1024, 2 );
        Assert.Equal( 1024, first.Length );
        Assert.Equal( 1024, second.Length );
        using var image1 = SKBitmap.Decode( first );
        using var image2 = SKBitmap.Decode( second );
        Assert.Equal( ( byte ) 1, image1.GetPixel( 0, 0 )
            .Red );

        Assert.Equal( ( byte ) 2, image2.GetPixel( 0, 0 )
            .Red );
    }
}
