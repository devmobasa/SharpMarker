using SkiaSharp;
using Wayscriber.Services.Capture;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

public sealed class ExportPixelsTests
{
    [Fact]
    public void CanvasCompositionRefusesMismatchedDesktopSizes( )
    {
        var png = ScenePngBuilder.Image( 4, 3, PngColor.Rgba, ( _, _ ) => new( 255, 255, 255, 128 ) );
        Assert.Throws<ArgumentException>( ( ) => ExportPixels.OverDesktop( new( 3, 3, new byte[36] ), png ) );
        Assert.Throws<ArgumentException>( ( ) => ExportPixels.OverDesktop( new( 4, 3, new byte[36] ), png ) );
    }

    [Fact]
    public void ReviewCropKeepsExactImagePixelsAndTransparencyWithoutCheckerboard( )
    {
        var png = ScenePngBuilder.Image( 4, 3, PngColor.Rgba,
            ( x, y ) => new( ( byte ) (x * 50), ( byte ) (y * 50), 100, x == 2 ? ( byte ) 0 : ( byte ) 255 ) );

        var prepared = ExportPixels.Prepare( png, new DiagnosticWorkerNotice( "Canvas" ) );
        Assert.Equal( 4, prepared.Width );
        Assert.Equal( 3, prepared.Height );
        var cropped = ExportPixels.Crop( prepared.Png, new( 1, 1, 3, 2 ) );
        using var bitmap = SKBitmap.Decode( cropped );
        Assert.NotNull( bitmap );
        Assert.Equal( 2, bitmap.Width );
        Assert.Equal( 1, bitmap.Height );
        Assert.Equal( new SKColor( 50, 50, 100 ), bitmap.GetPixel( 0, 0 ) );
        Assert.Equal( 0, bitmap.GetPixel( 1, 0 )
            .Alpha );

        Assert.Throws<ArgumentException>( ( ) => ExportPixels.Crop( png, new( 0, 0, 5, 3 ) ) );
        Assert.Throws<ArgumentException>( ( ) => ExportPixels.Crop( png[..^12], new( 0, 0, 1, 1 ) ) );
    }

    [Fact]
    public void PrepareReusesPngWhenWithinPreviewBoundsAndStillRefusesDamagedPng( )
    {
        var png = ScenePngBuilder.Image( 4, 3, PngColor.Rgba, ( _, _ ) => new( 20, 40, 60, 255 ) );

        var prepared = ExportPixels.Prepare( png, new DiagnosticWorkerNotice( "Canvas" ) );

        Assert.True( prepared.Preview.Span.SequenceEqual( prepared.Png.Span ) );
        Assert.Throws<ArgumentException>( ( ) => ExportPixels.Prepare( png[..^12], new DiagnosticWorkerNotice( "Canvas" ) ) );
    }

    [Fact]
    public void DecodeReturnsImmutableByDefaultAndMutableWhenRequested( )
    {
        var png = ScenePngBuilder.Image( 8, 6, PngColor.Rgba, ( _, _ ) => new( 20, 40, 60, 255 ) );

        using var readOnly = ExportPixels.Decode( png );
        using var mutable = ExportPixels.Decode( png, immutable: false );
        using var subset = new SKBitmap( );

        Assert.True( readOnly.IsImmutable );
        Assert.False( mutable.IsImmutable );
        Assert.True( mutable.ExtractSubset( subset, new SKRectI( 1, 1, 6, 5 ) ) );
        Assert.False( subset.IsImmutable );
    }
}
