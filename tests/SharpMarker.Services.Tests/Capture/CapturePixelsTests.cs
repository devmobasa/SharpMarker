using SharpMarker.Domain;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed class CapturePixelsTests
{
    [Fact]
    public void DesktopAlphaIsFlattenedOnBlackAndExactDimensionsAreEnforced( )
    {
        var png = ScenePngBuilder.Image( 2, 1, PngColor.Rgba, ( x, _ ) => x == 0 ? new( 255, 0, 0, 128 ) : new( 0, 0, 0, 0 ) );
        var encoded = CapturePixels.Encode( png, "png", 2, 1 );
        Assert.NotNull( encoded );
        using var image = SKBitmap.Decode( encoded );
        Assert.Equal( new SKColor( 128, 0, 0, 255 ), image.GetPixel( 0, 0 ) );
        Assert.Equal( SKColors.Black, image.GetPixel( 1, 0 ) );
        Assert.Null( CapturePixels.Encode( png, "png", 3, 1 ) );
        Assert.Null( CapturePixels.Encode( png[..^20], "png", 2, 1 ) );
    }

    [Fact]
    public void DirectBgraEncodesAsTheSamePng( )
    {
        var pixels = new RasterPixels( 2, 1, new byte[] { 0, 0, 255, 255, 255, 128, 0, 255 } );
        using var image = SKBitmap.Decode( CapturePixels.Png( pixels ) );
        Assert.Equal( new SKColor( 255, 0, 0 ), image.GetPixel( 0, 0 ) );
        Assert.Equal( new SKColor( 0, 128, 255 ), image.GetPixel( 1, 0 ) );
    }

    /// <summary>A part no output covers stays transparent, and PNG keeps it so; JPEG has no alpha and makes it black.</summary>
    [Fact]
    public void AGapBetweenOutputsIsTransparentInAPngAndBlackInAJpeg( )
    {
        var output = new CaptureGeometry( "TEST", 0, 20, 100, 50, 100,
            50 );

        var stitched = Assert.NotNull( CapturePixels.Stitch( new( 10, 0, 50, 40 ), 1, [(output, FakeDesktopCapture.Solid( 100, 50, 255, 0, 0 ))] ) );

        Assert.Equal( (40, 40), (stitched.Width, stitched.Height) );
        Assert.Equal( 0, stitched.Bgra.Span[(10 * 40 + 5) * 4 + 3] );
        Assert.Equal( 255, stitched.Bgra.Span[(30 * 40 + 5) * 4 + 3] );
        using var png = SKBitmap.Decode( CapturePixels.Encode( stitched, "png" ) );
        Assert.Equal( 0, png.GetPixel( 5, 10 )
            .Alpha );

        using var jpeg = SKBitmap.Decode( CapturePixels.Encode( stitched, "jpg" ) );
        Assert.True( jpeg.GetPixel( 5, 5 ) is { Alpha: 255, Red: < 8, Green: < 8, Blue: < 8 } );
    }

    [Fact]
    public void AScaledCropUsesTheActualRasterAndARoundedOutwardRegionOnANegativeOrigin( )
    {
        var output = new CaptureGeometry( "TEST", -4, -3, 4, 4, 8, 8 );
        var pixels = FakeDesktopCapture.Solid( 6, 6, 20, 30, 40 );
        var crop = Assert.NotNull( CapturePixels.Crop( pixels, output, new( -3, -2, -2, -1 ) ) );
        Assert.Equal( (2, 2), (crop.Width, crop.Height) );
        Assert.Null( CapturePixels.Crop( pixels, output, new( -4.25f, -2, -2, -1 ) ) );
    }

    /// <summary>Where outputs overlap, the source listed last wins: the caller lists the overlay's own output last.</summary>
    [Fact]
    public void TheLastListedOutputWinsAnOverlap( )
    {
        var mirror = new CaptureGeometry( "MIRROR", 0, 0, 100, 50, 100,
            50 );

        var test = new CaptureGeometry( "TEST", 0, 0, 100, 50, 200,
            100 );

        var stitched = Assert.NotNull( CapturePixels.Stitch( new( 0, 0, 100, 50 ), 2, [
            (mirror, FakeDesktopCapture.Solid( 100, 50, 0, 0, 255 )),
            (test, FakeDesktopCapture.Solid( 200, 100, 255, 0, 0 ))
        ] ) );

        Assert.Equal( (200, 100), (stitched.Width, stitched.Height) );
        Assert.Equal( [255, 0, 0, 255], stitched
            .Bgra.Span[..4]
            .ToArray( ) );
    }

    [Fact]
    public void AStitchLargerThanTheLimitIsRefused( ) =>
        Assert.Null( CapturePixels.Stitch( new( 0, 0, 9000, 9000 ), 1, [] ) );
}
