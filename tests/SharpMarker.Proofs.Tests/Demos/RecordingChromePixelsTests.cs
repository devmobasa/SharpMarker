using SharpMarker.Proofs.Demos;
using SkiaSharp;

namespace SharpMarker.Proofs.Tests;

public sealed class RecordingChromePixelsTests
{
    [Theory]
    [InlineData( "controls window", 2, 8 )]
    [InlineData( "toolbar", 14, 2 )]
    [InlineData( "notice", 45, 52 )]
    [InlineData( "cursor", 43, 22 )]
    [InlineData( "palette", 31, 37 )]
    public void AChromePixelOutsideTheInkMakesTheFrameFail( string chrome, int x, int y )
    {
        var ink = new SKRectI( 12, 22, 31, 36 );
        using var clean = new SKBitmap( 64, 64 );
        using var delivered = new SKBitmap( 64, 64 );
        clean.Erase( SKColors.White );
        delivered.Erase( SKColors.White );
        delivered.SetPixel( ink.MidX, ink.MidY, SKColors.Black );

        Assert.True( ScreenRecordingCapture.OutsideInkIsClean( delivered, clean, ink ) );

        delivered.SetPixel( x, y, SKColors.Black );

        Assert.False( ScreenRecordingCapture.OutsideInkIsClean( delivered, clean, ink ), chrome );
    }
}
