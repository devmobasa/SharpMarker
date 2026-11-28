using SkiaSharp;

namespace SharpMarker.TestSupport;

/// <summary>
/// Scene images whose expected pixels are known from their definition, not from the renderer: a pattern in which
/// every pixel differs from its neighbours in every channel, and images of solid blocks.
/// </summary>
internal static class ScenePixels
{
    /// <summary>An opaque colour that differs from each neighbour's in every channel, so any resampling shows.</summary>
    public static SKColor Pattern( int x, int y ) => new( ( byte ) (x * 37 + y * 11), ( byte ) ((x * 13) ^ (y * 29)), ( byte ) (x * 7 + y * 53 + 91) );

    /// <summary>The colour of block (<paramref name="column"/>, <paramref name="row"/>) in <see cref="Blocks"/>.</summary>
    public static SKColor Block( int column, int row ) => new( ( byte ) (40 + 60 * column), ( byte ) (30 + 70 * row), ( byte ) (200 - 25 * (column + row)) );

    /// <summary>
    /// An opaque image of <paramref name="columns"/> × <paramref name="rows"/> solid blocks of <paramref name="size"/>
    /// pixels. Linear filtering reproduces a block's colour exactly wherever both taps fall inside that block.
    /// </summary>
    public static byte[] Blocks( int columns, int rows, int size ) =>
        ScenePngBuilder.Image( columns * size, rows * size, PngColor.Rgb, ( x, y ) => Block( x / size, y / size ) );

    /// <summary>
    /// The block whose colour linear filtering reproduces exactly at the centre of output pixel
    /// <paramref name="pixel"/>, or <see langword="null"/> when its two taps straddle a block edge.
    /// </summary>
    /// <param name="pixel">The output pixel index on one axis.</param>
    /// <param name="start">Where the image starts on that axis, in output pixels.</param>
    /// <param name="texelsPerPixel">Image pixels per output pixel on that axis.</param>
    /// <param name="size">The block size in image pixels.</param>
    /// <param name="blocks">The number of blocks on that axis.</param>
    public static int? BlockAt( int pixel, double start, double texelsPerPixel, int size, int blocks )
    {
        // Linear filtering samples texel centres: the image coordinate of the pixel centre, less half a texel.
        var texel = (pixel + 0.5 - start) * texelsPerPixel - 0.5;
        var first = Math.Clamp( ( int ) Math.Floor( texel ), 0, blocks * size - 1 );
        var second = Math.Clamp( first + 1, 0, blocks * size - 1 );

        return first / size == second / size && texel > -0.5 && texel < blocks * size - 0.5 ? first / size : null;
    }

    /// <summary>
    /// Source over, per channel, of a straight-alpha colour over an opaque one, the value an 8-bit
    /// premultiplied pipeline produces to within one level.
    /// </summary>
    public static SKColor Over( SKColor source, SKColor opaque )
    {
        byte Channel( byte top, byte bottom ) => ( byte ) Math.Round( top * source.Alpha / 255.0 + bottom * (1 - source.Alpha / 255.0) );

        return new SKColor( Channel( source.Red, opaque.Red ), Channel( source.Green, opaque.Green ), Channel( source.Blue, opaque.Blue ) );
    }

    /// <summary>Asserts that every channel of <paramref name="actual"/> is within one level of <paramref name="expected"/>.</summary>
    public static void Near( SKColor expected, SKColor actual )
    {
        Assert.True(
            Math.Abs( expected.Red - actual.Red ) <= 1 &&
            Math.Abs( expected.Green - actual.Green ) <= 1 &&
            Math.Abs( expected.Blue - actual.Blue ) <= 1 &&
            Math.Abs( expected.Alpha - actual.Alpha ) <= 1, $"Expected {expected} within one level, got {actual}." );
    }
}
