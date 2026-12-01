using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed partial class MarkdownExportServiceTests
{
    [Theory]
    [InlineData( RedactionMode.BlackOut )]
    [InlineData( RedactionMode.Secure )]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    [Trait( "Category", "Linux" )]
    public void MarkdownPictureHasExactlyThePixelsPdfEmbedsAndNeverTheCoveredSource( RedactionMode mode )
    {
        using var fixture = new ExportFixture( 1 );
        var source = ScenePngBuilder.Image( 320, 240, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, ( byte ) (x ^ y) ) );
        var asset = new AssetInfo( new( new string( 'a', 64 ) ), "image/png", 320, 240, source.Length );
        var scene = fixture.Request.Snapshot.Document.Active with
        {
            Background = new ImageBackground( asset.Id, ImageFit.Contain ) { Frame = new( 0, 0, 320, 240 ) },
            Shapes =
            [
                new RedactionShape
                {
                    Id = ShapeId.New( ), Placement = new( new( 30, 40 ), 0 ), Style = fixture.Request.Snapshot.Tools.StyleFor( Tool.Redaction ),
                    Area = new( RedactionAreaKind.Rectangle, new( 160, 120 ) ), Mode = mode
                }
            ]
        };

        var snapshot = fixture.Request.Snapshot with
        {
            Document = fixture.Request.Snapshot.Document with { Scenes = [scene], Assets = fixture.Request.Snapshot.Document.Assets.Add( asset.Id, asset ) }
        };

        var request = fixture.Request with { Snapshot = snapshot };
        ReadOnlyMemory<byte>? Assets( AssetId id ) => id == asset.Id ? source : null;

        var saved = new MarkdownExportService( ).Save( request, fixture.Capture, new( ), 1, Assets, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken );
        var file = Assert.IsType<CaptureFileResult.Published>( saved );
        using var picture = SKBitmap.Decode( Path.Combine( Path.GetDirectoryName( file.Path )!, "page-01.png" ) );
        var pdf = PdfExportService.Prepare( snapshot, request.Pages, request.Name, 1, Assets, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken );
        var bytes = Assert.IsType<byte[]>( pdf.Value );
        Assert.Equal( (320, 240), (picture.Width, picture.Height) );
        var pixels = RgbImage( bytes );
        var actual = new byte[picture.Width * picture.Height * 3];
        for ( var y = 0; y < picture.Height; y++ )
        {
            for ( var x = 0; x < picture.Width; x++ )
            {
                var color = picture.GetPixel( x, y );
                var offset = (y * picture.Width + x) * 3;
                actual[offset] = color.Red;
                actual[offset + 1] = color.Green;
                actual[offset + 2] = color.Blue;
            }
        }

        Assert.Equal( pixels, actual );
        using var original = SKBitmap.Decode( source );
        Assert.NotEqual( original.GetPixel( 81, 81 ), picture.GetPixel( 81, 81 ) );
        if ( mode == RedactionMode.BlackOut )
        {
            Assert.Equal( SKColors.Black, picture.GetPixel( 81, 81 ) );
        }
    }

    private static byte[] RgbImage( byte[] pdf )
    {
        var encoded = Encoding.Latin1.GetString( pdf );
        var images = Regex.Matches( encoded, @"<<[^<>]*?/Subtype /Image[^<>]*?/ColorSpace /DeviceRGB[^<>]*?>>\s*stream\r?\n",
            RegexOptions.Singleline | RegexOptions.CultureInvariant );
        var image = Assert.Single( images.Cast<Match>( ) );
        Assert.Contains( "/Filter /FlateDecode", image.Value );
        var length = Regex.Match( image.Value, @"/Length (\d+)", RegexOptions.CultureInvariant );
        Assert.True( length.Success );
        var count = int.Parse( length.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture );
        using var compressed = new MemoryStream( pdf, image.Index + image.Length, count );
        using var inflater = new ZLibStream( compressed, CompressionMode.Decompress );
        using var decoded = new MemoryStream( );
        inflater.CopyTo( decoded );

        return decoded.ToArray( );
    }
}
