using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class ReviewLightboxTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void CutBandDimsOnlyTheRemovedBandAndShowsItsTwoEdgesWithoutTrimGrips( bool rows )
    {
        var png = ScenePngBuilder.Image( 40, 40, PngColor.Rgba, ( _, _ ) => SKColors.Blue );
        using var text = new SkiaTextLayoutEngine( );
        using var composer = new FrameComposer( text, _ => null );
        using var pixels = new SKBitmap( 200, 150, SKColorType.Bgra8888, SKAlphaType.Premul );
        var band = rows ? new Rect2( 20, 50, 120, 70 ) : new Rect2( 50, 20, 70, 120 );
        var visual = new ReviewVisual( png, new( 20, 20, 120, 120 ), new( 20, 20, 120, 120 ), DimTrim: true )
        {
            CutBand = band,
            CutRows = rows,
            CropLocked = true
        };

        composer.Render( pixels, [new( new( NodeLayer.Overlay, "review:image", 0 ), new( 0, 0, 200, 150 ), NodeSpace.Screen, visual )],
            new( new( 200, 150 ) ) );

        Assert.Equal( SKColors.Blue, pixels.GetPixel( 90, 90 ) );
        Assert.InRange( pixels.GetPixel( 60, 60 ).Blue, ( byte ) 130, ( byte ) 160 );
        Assert.True( pixels.GetPixel( rows ? 60 : 50, rows ? 50 : 60 ).Red > 200 );
        Assert.True( pixels.GetPixel( rows ? 60 : 69, rows ? 69 : 60 ).Red > 200 );
        Assert.Equal( SKColors.Blue, pixels.GetPixel( 22, 22 ) );
    }

    [Fact]
    public void RegionReviewDimsTrimmedPixelsButKeepsTheSelectedPixelsUnchanged( )
    {
        var png = ScenePngBuilder.Image( 40, 40, PngColor.Rgba, ( _, _ ) => SKColors.Blue );
        using var text = new SkiaTextLayoutEngine( );
        using var composer = new FrameComposer( text, _ => null );
        using var pixels = new SKBitmap( 200, 150, SKColorType.Bgra8888, SKAlphaType.Premul );
        var visual = new ReviewVisual( png, new( 20, 20, 120, 120 ), new( 40, 40, 100, 100 ), DimTrim: true );
        composer.Render( pixels, [new( new( NodeLayer.Overlay, "review:image", 0 ), new( 0, 0, 200, 150 ), NodeSpace.Screen, visual )],
            new( new( 200, 150 ) ) );

        Assert.Equal( SKColors.Blue, pixels.GetPixel( 60, 60 ) );
        Assert.InRange( pixels.GetPixel( 30, 60 )
            .Blue, 90, 120 );

        Assert.InRange( pixels.GetPixel( 60, 30 )
            .Blue, 90, 120 );

        Assert.InRange( pixels.GetPixel( 110, 60 )
            .Blue, 90, 120 );

        Assert.InRange( pixels.GetPixel( 60, 110 )
            .Blue, 90, 120 );
    }

    /// <summary>
    /// Behind transparent pixels the checkerboard is opaque light and dark grey, from a light cell at the image's top left, whatever the scrim
    /// around it.
    /// </summary>
    [Fact]
    public void TheCheckerboardBehindTransparentPixelsIsOpaqueFromTheImagesCorner( )
    {
        var png = ScenePngBuilder.Image( 20, 20, PngColor.Rgba, ( _, _ ) => SKColors.Transparent );
        using var text = new SkiaTextLayoutEngine( );
        using var composer = new FrameComposer( text, _ => null );
        using var pixels = new SKBitmap( 200, 150, SKColorType.Bgra8888, SKAlphaType.Premul );
        var visual = new ReviewVisual( png, new( 20, 20, 120, 120 ), new( 20, 20, 120, 120 ) );

        composer.Render( pixels, [
            new( new( NodeLayer.Background, "scene", 0 ), new( 0, 0, 200, 150 ), NodeSpace.Screen,
                new Backdrop( new( 255, 255, 255 ), null ) ),
            new( new( NodeLayer.Overlay, "review:image", 0 ), new( 0, 0, 200, 150 ), NodeSpace.Screen, visual )
        ], new( new( 200, 150 ) ) );

        Assert.Equal( new SKColor( 200, 200, 200 ), pixels.GetPixel( 24, 36 ) );
        Assert.Equal( new SKColor( 160, 160, 160 ), pixels.GetPixel( 32, 36 ) );
    }

    [Fact]
    public void ReviewPaintsThePreparedPixelsWithAnUnexportedCheckerboardAndCropBorder( )
    {
        var png = ScenePngBuilder.Image( 20, 20, PngColor.Rgba, ( x, _ ) => x < 10 ? SKColors.Blue : SKColors.Transparent );
        using var text = new SkiaTextLayoutEngine( );
        using var composer = new FrameComposer( text, _ => null );
        using var pixels = new SKBitmap( 200, 150, SKColorType.Bgra8888, SKAlphaType.Premul );
        var visual = new ReviewVisual( png, new( 20, 20, 120, 120 ), new( 20, 20, 70, 120 ) );
        composer.Render( pixels, [
            new( new( NodeLayer.Background, "scene", 0 ), new( 0, 0, 200, 150 ), NodeSpace.Screen,
                new Backdrop( new( 255, 255, 255 ), null ) ),
            new( new( NodeLayer.Overlay, "review:image", 0 ), new( 0, 0, 200, 150 ), NodeSpace.Screen, visual )
        ], new( new( 200, 150 ) ) );

        Assert.Equal( SKColors.Blue, pixels.GetPixel( 40, 60 ) );
        Assert.NotEqual( pixels.GetPixel( 88, 60 ), pixels.GetPixel( 96, 60 ) );
        Assert.True( pixels.GetPixel( 5, 5 )
                         .Red <
                     100 );

        Assert.NotEqual( SKColors.Blue, pixels.GetPixel( 20, 20 ) );
    }
}
