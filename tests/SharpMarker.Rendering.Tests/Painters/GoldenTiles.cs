using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Compares two pictures in square tiles, so a changed word, a missing icon or a lost caret counts the same in a large picture as in a
/// small one, while antialiasing noise scattered over the whole picture still passes.
/// </summary>
internal static class GoldenTiles
{
    /// <summary>The channel difference a smoothed edge may show on another processor.</summary>
    internal const int ChannelTolerance = 3;

    internal const int TilePixels = 32;

    /// <summary>
    /// Most differing pixels one tile of 1,024 may hold. Measured over the 310 approved pictures on Linux x64 - every picture whose content
    /// was current had 0 pixels outside the channel tolerance in every tile, with a largest channel difference of 1, and repeated runs were
    /// identical. The smallest real change, "color" against "colour" in a picker drawn at half size, reached 22 pixels in its worst tile.
    /// The other outdated pictures reached 60 to 544.
    /// </summary>
    internal const int MaximumTileDifference = 8;

    /// <summary>The tile with the most pixels outside the channel tolerance; the first one when none differs.</summary>
    internal static TileDifference Worst( SKBitmap expected, SKBitmap actual )
    {
        Assert.Equal( expected.Info, actual.Info );

        var columns = (actual.Width + TilePixels - 1) / TilePixels;
        var rows = (actual.Height + TilePixels - 1) / TilePixels;
        var counts = new int[columns * rows];
        var a = actual.Bytes;
        var e = expected.Bytes;
        for ( var pixel = 0; pixel < a.Length / 4; pixel++ )
        {
            if ( IsOutsideTolerance( a, e, pixel * 4 ) )
            {
                var column = pixel % actual.Width / TilePixels;
                var row = pixel / actual.Width / TilePixels;
                counts[row * columns + column]++;
            }
        }

        var most = counts.Max( );
        var worst = Array.IndexOf( counts, most );

        return new( most, worst % columns * TilePixels, worst / columns * TilePixels );
    }

    private static bool IsOutsideTolerance( byte[] actual, byte[] expected, int offset ) =>
        Math.Abs( actual[offset] - expected[offset] ) > ChannelTolerance ||
        Math.Abs( actual[offset + 1] - expected[offset + 1] ) > ChannelTolerance ||
        Math.Abs( actual[offset + 2] - expected[offset + 2] ) > ChannelTolerance ||
        Math.Abs( actual[offset + 3] - expected[offset + 3] ) > ChannelTolerance;
}

/// <summary>How many pixels differ in one tile, and the tile's left and top pixel.</summary>
internal readonly record struct TileDifference( int Pixels, int Left, int Top )
{
    internal bool IsAccepted => Pixels <= GoldenTiles.MaximumTileDifference;
}
