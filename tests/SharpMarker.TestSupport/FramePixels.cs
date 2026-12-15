using SkiaSharp;

namespace SharpMarker.TestSupport;

/// <summary>
/// Compares a frame with the frame it must equal, such as a partial repaint with a fresh composer's full one. On a difference it saves both
/// as PNGs beside the tests and fails, naming how many pixels differ, by how many levels at most, and the first of them.
/// </summary>
internal static class FramePixels
{
    /// <summary>
    /// Asserts that <paramref name="actual"/> has the pixels of <paramref name="expected"/>, but for at most <paramref name="strayPixels"/>
    /// single pixels; otherwise both frames are saved as <c>{name}-expected.png</c> and <c>{name}-actual.png</c>.
    /// </summary>
    public static void AssertSame( SKBitmap expected, SKBitmap actual, string context, string name, int strayPixels = 0 )
    {
        Assert.Equal( expected.Info, actual.Info );

        if ( Differences( expected, actual ) is not { } difference || difference.Pixels <= strayPixels )
        {
            return;
        }

        Save( expected, $"{name}-expected.png" );
        Save( actual, $"{name}-actual.png" );

        Assert.Fail( $"{context}: {difference}" );
    }

    /// <summary>How many pixels differ, by how much, and where the first is; none when every pixel is the same.</summary>
    private static Difference? Differences( SKBitmap expected, SKBitmap actual )
    {
        var want = expected.GetPixelSpan( );
        var have = actual.GetPixelSpan( );
        if ( want.SequenceEqual( have ) )
        {
            return null;
        }

        var pixels = 0;
        var largest = 0;
        var first = -1;
        var lastPixel = -1;
        for ( var index = 0; index < want.Length; index++ )
        {
            var gap = Math.Abs( want[index] - have[index] );
            largest = Math.Max( largest, gap );
            if ( gap == 0 )
            {
                continue;
            }

            var pixel = index / expected.BytesPerPixel;
            if ( pixel != lastPixel )
            {
                pixels++;
                lastPixel = pixel;
            }

            if ( first < 0 )
            {
                first = index;
            }
        }

        var x = first % expected.RowBytes / expected.BytesPerPixel;
        var y = first / expected.RowBytes;

        return new( pixels, largest, x, y, expected.GetPixel( x, y ), actual.GetPixel( x, y ) );
    }

    private static void Save( SKBitmap frame, string file )
    {
        using var image = SKImage.FromBitmap( frame );
        using var png = image.Encode( );

        File.WriteAllBytes( Path.Combine( AppContext.BaseDirectory, file ), png.ToArray( ) );
    }

    private readonly record struct Difference( int Pixels, int Levels, int X, int Y, SKColor Expected, SKColor Actual )
    {
        public override string ToString( ) =>
            $"{Pixels} pixels differ, by up to {Levels} levels; the first at {X},{Y} is {Actual} where {Expected} was expected";
    }
}
