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

    /// <summary>One pixel in this many of the whole picture may differ where the approved pictures were not painted.</summary>
    private const int ForeignAllowance = 1000;

    /// <summary>
    /// Whether the picture passes on this system. The approved pictures come from Linux, and the limit of a tile was measured there. macOS and
    /// Windows smooth the edges of letters in their own way, dozens of pixels to a tile, so they count over the whole picture. A picture with
    /// many words names how many pixels it may have there.
    /// </summary>
    internal static bool Accepts( SKBitmap expected, SKBitmap actual, int? foreignPixels = null )
    {
        if ( OperatingSystem.IsLinux( ) )
        {
            return Worst( expected, actual ).IsAccepted;
        }

        var allowed = foreignPixels ?? actual.Width * actual.Height / ForeignAllowance;

        return Total( expected, actual ) <= allowed;
    }

    /// <summary>The pixels of the whole picture outside the channel tolerance.</summary>
    internal static int Total( SKBitmap expected, SKBitmap actual ) => CountByTile( expected, actual ).Sum( );

    /// <summary>The tile with the most pixels outside the channel tolerance; the first one when none differs.</summary>
    internal static TileDifference Worst( SKBitmap expected, SKBitmap actual )
    {
        var counts = CountByTile( expected, actual );
        var columns = Columns( actual );
        var most = counts.Max( );
        var worst = Array.IndexOf( counts, most );

        return new( most, worst % columns * TilePixels, worst / columns * TilePixels );
    }

    private static int Columns( SKBitmap picture ) => (picture.Width + TilePixels - 1) / TilePixels;

    /// <summary>The pixels outside the channel tolerance in each tile, row by row.</summary>
    private static int[] CountByTile( SKBitmap expected, SKBitmap actual )
    {
        Assert.Equal( expected.Info, actual.Info );

        var columns = Columns( actual );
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

        return counts;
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
