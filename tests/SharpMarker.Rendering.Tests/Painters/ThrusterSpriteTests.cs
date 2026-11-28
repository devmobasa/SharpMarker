using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>The thruster's sprites store each pixel premultiplied exactly as Skia's own <see cref="SKBitmap.SetPixel"/> stores it.</summary>
public sealed class ThrusterSpriteTests
{
    private const int Side = 256;

    [Fact]
    public void EveryChannelLevelAtEveryAlphaIsStoredAsSkiaStoresIt( )
    {
        using var sprite = ThrusterPainter.Sprite( Side, Side, Levels );
        using var expected = new SKBitmap( Side, Side, SKColorType.Rgba8888, SKAlphaType.Premul );
        for ( var y = 0; y < Side; y++ )
        {
            for ( var x = 0; x < Side; x++ )
            {
                var (color, coverage) = Levels( Centre( x ), Centre( y ) );
                expected.SetPixel( x, y, color.WithAlpha( ( byte ) MathF.Round( Math.Clamp( coverage, 0, 1 ) * 255 ) ) );
            }
        }

        using var actual = new SKBitmap( expected.Info );
        Assert.True( sprite.ReadPixels( actual.Info, actual.GetPixels( ), actual.RowBytes, 0, 0 ) );

        Assert.Equal( expected.Bytes, actual.Bytes );
    }

    // Column x carries channel levels x, 255 - x and x * 7 % 256; row y carries coverage y / 255, plus out-of-range coverage at the ends.
    private static (SKColor Color, float Coverage) Levels( float u, float v )
    {
        var x = Index( u );
        var y = Index( v );
        var coverage = y switch
        {
            0 => -0.5f,
            Side - 1 => 1.5f,
            _ => y / 255f
        };

        return (new SKColor( ( byte ) x, ( byte ) (255 - x), ( byte ) (x * 7 % 256) ), coverage);
    }

    private static float Centre( int index ) => (index + 0.5f) / Side * 2 - 1;

    private static int Index( float centre ) => ( int ) MathF.Round( (centre + 1) / 2 * Side - 0.5f );
}
