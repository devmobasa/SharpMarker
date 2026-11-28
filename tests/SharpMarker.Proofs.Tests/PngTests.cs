using SkiaSharp;

namespace SharpMarker.Proofs.Tests;

public sealed class PngTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-proof-png-" ).FullName;

    [Fact]
    public void DifferenceBoundsCoverEveryChangedPixelIncludingAlphaOnlyChanges( )
    {
        using var first = Solid( 8, 6, new SKColor( 10, 20, 30, 255 ) );
        using var second = first.Copy( );
        Assert.Null( Png.DifferenceBounds( first, second ) );

        second.SetPixel( 2, 1, new SKColor( 10, 20, 31, 255 ) );
        second.SetPixel( 5, 4, new SKColor( 10, 20, 30, 254 ) );

        Assert.Equal( new SKRectI( 2, 1, 6, 5 ), Png.DifferenceBounds( first, second ) );
        Assert.Equal( 1, Png.Difference( first, second )
            .Maximum );
    }

    [Fact]
    public void ImagesOfDifferentSizesFailInsteadOfComparingAPart( )
    {
        using var first = Solid( 4, 4, SKColors.Red );
        using var second = Solid( 4, 5, SKColors.Red );

        Assert.Throws<ProofFailure>( ( ) => Png.DifferenceBounds( first, second ) );
    }

    [Fact]
    public void SavedImagesLoadBackWithTheSamePixelsCropsAndColours( )
    {
        var path = Path.Combine( _root, "solid.png" );
        Png.SaveSolid( path, 6, 4, new SKColor( 40, 100, 200, 255 ) );
        using var loaded = Png.Load( path );
        loaded.SetPixel( 1, 1, SKColors.White );

        Assert.Equal( ( byte ) 40, Png.Pixel( loaded, 0, 0 )
            .R );

        Assert.Equal( "#2864C8", Png.Hex( Png.Pixel( loaded, 3, 3 ) ) );
        Assert.Equal( 2, Png.Colors( loaded ) );
        using var crop = Png.Crop( loaded, new SKRectI( 1, 1, 3, 3 ) );
        Assert.Equal( (2, 2), (crop.Width, crop.Height) );
        Assert.Equal( "#FFFFFF", Png.Hex( Png.Pixel( crop, 0, 0 ) ) );
    }

    [Fact]
    public void TranslucentPixelsLoadWithTheExactColourTheFileStores( )
    {
        var first = Path.Combine( _root, "red-39.png" );
        var second = Path.Combine( _root, "red-40.png" );
        SaveTranslucent( first, 39 );
        SaveTranslucent( second, 40 );
        using var a = Png.Load( first );
        using var b = Png.Load( second );

        Assert.Equal( (( byte ) 39, ( byte ) 0, ( byte ) 0, ( byte ) 128), Png.Pixel( a, 0, 0 ) );
        Assert.Equal( new SKRectI( 0, 0, 2, 2 ), Png.DifferenceBounds( a, b ) );
    }

    [Fact]
    public void CountingUnlikePixelsClipsTheAreaAndComparesAlphaToo( )
    {
        var expected = new SKColor( 10, 20, 30, 128 );
        using var image = Solid( 4, 3, expected );
        image.SetPixel( 0, 0, new( 10, 20, 30, 127 ) );
        image.SetPixel( 3, 2, SKColors.White );

        Assert.Equal( 1, Png.CountNotColor( image, new( -1, -1, 3, 2 ), expected ) );
        Assert.Equal( 2, Png.CountNotColor( image, new( -1, -1, 6, 5 ), expected ) );
        Assert.Equal( 0, Png.CountNotColor( image, new( 4, 0, 6, 3 ), expected ) );
    }

    /// <summary>Writes the unpremultiplied bytes directly, so the file holds exactly this red at half alpha.</summary>
    private static void SaveTranslucent( string path, byte red )
    {
        using var image = new SKBitmap( 2, 2, SKColorType.Rgba8888, SKAlphaType.Unpremul );
        var pixels = image.GetPixelSpan( );
        for ( var offset = 0; offset < pixels.Length; offset += 4 )
        {
            pixels[offset] = red;
            pixels[offset + 1] = 0;
            pixels[offset + 2] = 0;
            pixels[offset + 3] = 128;
        }

        Png.Save( image, path );
    }

    private static SKBitmap Solid( int width, int height, SKColor color )
    {
        var image = new SKBitmap( width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul );
        image.Erase( color );

        return image;
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
