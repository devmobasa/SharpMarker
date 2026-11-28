namespace SharpMarker.Interaction.Tests;

public sealed class ReviewGeometryTests
{
    [Fact]
    public void LightboxNeverUpscalesAndCropMovesAndResizesWithinIntegerPixels( )
    {
        var fit = ReviewGeometry.Fit( new( 1000, 800 ), 100, 50 );
        Assert.Equal( 100, fit.Width );
        Assert.Equal( 50, fit.Height );
        Assert.Equal( 450, fit.Left );
        var image = new PixelCrop( 0, 0, 100, 50 );
        var crop = new PixelCrop( 10, 10, 40, 30 );
        Assert.Equal( new PixelCrop( 70, 30, 100, 50 ), ReviewGeometry.Drag( crop, image, CropHandle.Move, new( 0, 0 ), new( 200, 200 ) ) );
        Assert.Equal( new PixelCrop( 39, 10, 40, 30 ), ReviewGeometry.Drag( crop, image, CropHandle.Left, new( 0, 0 ), new( 200, 0 ) ) );
        Assert.Equal( new PixelCrop( 0, 0, 1, 1 ), ReviewGeometry.Drag( crop, image, CropHandle.NewRectangle, new( -20, -20 ), new( -5, -5 ) ) );
    }
}
