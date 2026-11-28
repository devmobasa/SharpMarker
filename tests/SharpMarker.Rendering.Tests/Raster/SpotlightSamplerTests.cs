using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class SpotlightSamplerTests
{
    [Theory]
    [InlineData( SKColorType.Bgra8888 )]
    [InlineData( SKColorType.Rgba8888 )]
    public void BilinearSamplingMatchesSkiaWithAlphaAndBothChannelOrders( SKColorType order )
    {
        using var sourcePixels = new SKBitmap( 127, 93, order, SKAlphaType.Premul );
        for ( var y = 0; y < sourcePixels.Height; y++ )
        {
            for ( var x = 0; x < sourcePixels.Width; x++ )
            {
                sourcePixels.SetPixel( x, y, new( ( byte ) (x * 2), ( byte ) (y * 2), ( byte ) (x + y), ( byte ) (80 + x) ) );
            }
        }

        using var source = SKImage.FromBitmap( sourcePixels );
        using var actual = new SKBitmap( 53, 39, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( actual.Info );
        using var canvas = new SKCanvas( expected );
        using var replace = new SKPaint { BlendMode = SKBlendMode.Src };
        using var sampler = new SpotlightSampler( );
        var sampled = new SKRect( 13.13f, 9.37f, 39.6f, 28.2f );
        canvas.DrawImage( source, sampled, SKRect.Create( actual.Width, actual.Height ), new SKSamplingOptions( SKFilterMode.Linear ), replace );
        Assert.True( sampler.TrySample( source, actual, sampled ) );
        var a = actual.Bytes;
        var e = expected.Bytes;
        for ( var index = 0; index < a.Length; index++ )
        {
            Assert.InRange( Math.Abs( a[index] - e[index] ), 0, 2 );
        }
    }
}
