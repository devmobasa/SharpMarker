using SharpMarker.Services.Capture;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed class CaptureBundleMarksTests
{
    [Fact]
    public void BadgesForMarksWithTheSameOriginGetSeparateSpace( )
    {
        var white = FakeDesktopCapture.Solid( 100, 80, 255, 255, 255 );
        var png = CapturePixels.Png( white );
        Assert.NotNull( png );

        var mark = new CaptureBundleMark( 1, "rectangle", default, new( 20, 40, 35, 55 ), "#FF0000", null, null, null, null, null );

        var numbered = CaptureBundleMarks.NumberedImage( png, [mark, mark with { Number = 2 }], TestContext.Current.CancellationToken );

        using var image = SKBitmap.Decode( numbered );
        Assert.Equal( SKColors.Black, image.GetPixel( 21, 22 ) );
        Assert.Equal( SKColors.Black, image.GetPixel( 21, 41 ) );
    }
}
