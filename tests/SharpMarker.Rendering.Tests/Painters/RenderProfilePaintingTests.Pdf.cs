using System.IO.Compression;
using System.Text;
using SharpMarker.Domain;

namespace SharpMarker.Rendering.Tests;

public sealed partial class RenderProfilePaintingTests
{
    [Fact]
    public void ACustomPdfEmbedsRemappedPixelsEvenForAPageWithoutFilters( )
    {
        var scene = Scene.Create( "Custom PDF", new BoardBackground( new( 255, 255, 255 ) ) ) with
        {
            Shapes = [ComposerTests.Box( 100, 100, Red )]
        };

        var page = new PdfPage( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new( new( 400, 300 ) ) );
        var pdf = DocumentPdf.Render( [page], "Custom PDF", 1, _ => null, _ => null, DateTimeOffset.UnixEpoch,
            ComposerTests.Font( ), TestContext.Current.CancellationToken, InkColors.Custom( Mapping( ), Config.StrokeHalo.Off ) );

        var text = Encoding.Latin1.GetString( pdf );
        var image = text.IndexOf( "/Subtype /Image", StringComparison.Ordinal );
        Assert.True( image >= 0, "A custom-profile page needs a final raster" );
        var start = text.IndexOf( "stream\n", image, StringComparison.Ordinal ) + "stream\n".Length;
        var end = text.IndexOf( "endstream", start, StringComparison.Ordinal );
        using var stream = new ZLibStream( new MemoryStream( pdf[start..end] ), CompressionMode.Decompress );
        using var decoded = new MemoryStream( );
        stream.CopyTo( decoded );
        var pixels = decoded.ToArray( );
        var blue = 0;
        var red = 0;
        for ( var index = 0; index + 2 < pixels.Length; index += 3 )
        {
            if ( pixels[index] == 0 && pixels[index + 1] == 0 && pixels[index + 2] == 255 )
            {
                blue++;
            }

            if ( pixels[index] == 255 && pixels[index + 1] == 0 && pixels[index + 2] == 0 )
            {
                red++;
            }
        }

        Assert.True( blue > 100, "The PDF must hold a visible area of remapped blue ink" );
        Assert.Equal( 0, red );
    }
}
