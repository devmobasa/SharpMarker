using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>The rasters kept for live layers: a raster whose rebuild throws leaves nothing disposed in the cache.</summary>
public sealed class LiveRasterCacheTests
{
    /// <summary>Wider than any bitmap Skia makes, so growing a raster to it throws, as an allocation that fails would.</summary>
    private const float RefusedWidthPixels = 1 << 29;

    private static readonly Action<SKCanvas, Rect2?> Fill = ( raster, _ ) => raster.DrawColor( SKColors.Red );

    // A regression here ends the test host with SIGSEGV, so the Rendering run shows "aborted" with no test name: look here first.
    [Fact]
    public void ARasterWhoseRebuildThrowsIsMadeAgainByTheNextPaint( )
    {
        using var cache = new LiveRasterCache( );
        using var target = ComposerTests.Target( );
        using var canvas = new SKCanvas( target );
        var small = new Rect2( 0, 0, 100, 100 );
        var refused = new Rect2( 0, 0, RefusedWidthPixels, 100 );
        var node = new DisplayNode( new( NodeLayer.Overlay, "live", 0 ), small, NodeSpace.Screen, "first" );
        cache.Paint( canvas, node, small, small, Fill );

        Assert.ThrowsAny<Exception>( ( ) => cache.Paint( canvas, node with { Payload = "grown" }, refused, refused, Fill ) );
        cache.Paint( canvas, node with { Payload = "again" }, small, new( 0, 0, 400, 300 ), Fill );

        Assert.Equal( SKColors.Red, target.GetPixel( 50, 50 ) );
    }

}
