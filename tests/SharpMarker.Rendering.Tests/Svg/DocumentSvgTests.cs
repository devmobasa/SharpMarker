using System.Diagnostics;
using System.Text;
using System.Xml.Linq;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;
using FontNames = SharpMarker.Domain.FontNames;

namespace SharpMarker.Rendering.Tests;

/// <summary>Pages as SVG: paths and embedded images in document units, outlined text, and nothing a redaction covers.</summary>
public sealed class DocumentSvgTests( ITestOutputHelper output )
{
    private static readonly Size2 Screen = new( 640, 400 );

    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private static readonly XNamespace XLink = "http://www.w3.org/1999/xlink";

    private static readonly SKColor Secret = new( 201, 17, 203 );

    [Theory]
    [InlineData( "Hello SVG" )]
    [InlineData( "中文" )]
    [Trait( "Category", "MacKnownFailure" )]
    public void TextIsOutlinedSoAFileNeedsNoFont( string content )
    {
        var scene = Scene.Create( "Text" ) with
        {
            Shapes = [new TextShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 20, 20 ), 0 ),
                Style = Session.Create( ).Tools.StyleFor( Tool.Text ),
                TextStyle = new( FontNames.Sans, 24, Halo: false ),
                Text = content
            }]
        };

        var xml = Render( Page( scene ) );

        Assert.Equal( "640", xml.Attribute( "width" )?.Value );
        Assert.Equal( "400", xml.Attribute( "height" )?.Value );
        Assert.Equal( "0 0 640 400", xml.Attribute( "viewBox" )?.Value );
        Assert.NotEmpty( xml.Descendants( Svg + "path" ) );
        Assert.Empty( xml.Descendants( Svg + "text" ) );
        Assert.Empty( xml.Descendants( Svg + "image" ) );
        Assert.DoesNotContain( content, xml.ToString( ), StringComparison.Ordinal );
        Assert.DoesNotContain( "font-family", xml.ToString( ), StringComparison.Ordinal );
    }

    [Fact]
    public void ADrawingStaysVectorOnItsPaperWhileALivePageHasNoBackground( )
    {
        var shapes = new Shape[] { ComposerTests.Box( 100, 100 ) };
        var look = BoardLook.Solid( new( 248, 249, 252 ) ) with { Paper = new( PaperKind.Grid, 40 ) };
        var paper = Scene.Create( "Board", new InheritBackground( ) ) with { Shapes = [.. shapes] };
        var live = Scene.Create( "Live" ) with { Shapes = [.. shapes] };

        var onPaper = Render( new PdfPage( paper, Backdrop.Of( look, paper.Background ), new( Screen ) ) );
        var overDesktop = Render( Page( live ) );

        Assert.NotEmpty( onPaper.Descendants( Svg + "pattern" ) );
        Assert.Contains( "#F8F9FC", onPaper.ToString( ), StringComparison.OrdinalIgnoreCase );
        Assert.DoesNotContain( "#F8F9FC", overDesktop.ToString( ), StringComparison.OrdinalIgnoreCase );
        Assert.Empty( overDesktop.Descendants( Svg + "image" ) );
        Assert.NotEmpty( overDesktop.Descendants( Svg + "rect" ).Concat( overDesktop.Descendants( Svg + "path" ) ) );
    }

    [Fact]
    public void AnImageEmbedsAsAPngOfItsOwnPixels( )
    {
        var png = ScenePngBuilder.Image( 64, 64, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, 90 ) );
        var (asset, shape) = Picture( png, 64, 64, new( 40, 40 ), new( 128, 128 ) );
        var scene = Scene.Create( "Image" ) with { Shapes = [shape] };

        var xml = Render( Page( scene ), png, asset );

        using var image = Assert.Single( Embedded( xml ) );
        Assert.Equal( (64, 64), (image.Width, image.Height) );
        Assert.Equal( new SKColor( 10, 20, 90 ), image.GetPixel( 10, 20 ) );
    }

    /// <summary>The rule of the format: whatever a redaction covers is nowhere in the file, in a path or in any embedded image.</summary>
    [Theory]
    [InlineData( RedactionMode.BlackOut )]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void NothingARedactionCoversSurvivesInTheFile( RedactionMode mode )
    {
        var png = ScenePngBuilder.Image( 128, 128, PngColor.Rgba, ( _, _ ) => Secret );
        var (asset, shape) = Picture( png, 128, 128, new( 100, 100 ), new( 128, 128 ) );
        var cover = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 60, 60 ), 0 ),
            Style = Session.Create( ).Tools.StyleFor( Tool.Pen ),
            Area = new( RedactionAreaKind.Rectangle, new( 220, 220 ) ),
            Mode = mode
        };

        var scene = Scene.Create( "Covered" ) with { Shapes = [ComposerTests.Box( 10, 10 ), shape, cover] };

        var xml = Render( Page( scene ), png, asset );

        Assert.Empty( xml.Descendants( Svg + "path" ) );
        using var picture = Assert.Single( Embedded( xml ) );
        Assert.Equal( (640, 400), (picture.Width, picture.Height) );
        Assert.DoesNotContain( picture.Pixels, pixel => IsNear( pixel, Secret ) );
    }

    [Fact]
    public void ACropKeepsOnlyItsCropInTheFile( )
    {
        var png = ScenePngBuilder.Image( 128, 128, PngColor.Rgba, ( x, _ ) => x < 64 ? new( 30, 120, 40 ) : Secret );
        var (asset, shape) = Picture( png, 128, 128, new( 100, 100 ), new( 64, 128 ) );
        var scene = Scene.Create( "Crop" ) with { Shapes = [shape with { Crop = new( 0, 0, 64, 128 ) }] };

        var xml = Render( Page( scene ), png, asset );

        using var image = Assert.Single( Embedded( xml ) );
        Assert.InRange( image.Width, 64, 65 );
        Assert.DoesNotContain( image.Pixels, pixel => IsNear( pixel, Secret ) );
    }

    /// <summary>A colour emoji has no outline: the page becomes a picture rather than losing it.</summary>
    [Fact]
    public void TextWithoutOutlinesBecomesAPictureInsteadOfVanishing( )
    {
        using var picture = Assert.Single( Embedded( Render( EmojiPage( ) ) ) );

        Assert.Equal( (640, 400), (picture.Width, picture.Height) );
        Assert.Contains( picture.Pixels, pixel => pixel.Alpha > 0 );
    }

    [Fact]
    [Trait( "Category", "Measurement" )]
    public void MeasureGlyphFallback( ) => Measure( [EmojiPage( )], _ => null, _ => null );

    private static PdfPage EmojiPage( )
    {
        const int Emoji = 0x1F600;
        using var face = SKFontManager.Default.MatchCharacter( Emoji );
        using var font = face is null ? null : new SKFont( face, 24 );
        using var path = font?.GetGlyphPath( font.GetGlyph( Emoji ) );
        if ( face is null || path is not null )
        {
            Assert.Skip( "This machine has no colour emoji font." );
        }

        var scene = Scene.Create( "Emoji" ) with
        {
            Shapes = [new TextShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 20, 20 ), 0 ),
                Style = Session.Create( ).Tools.StyleFor( Tool.Text ),
                TextStyle = new( FontNames.Sans, 48, Halo: false ),
                Text = "\U0001F600"
            }]
        };

        return Page( scene );
    }

    /// <summary>The layout cache must not hide a missing outline: a second page with the same emoji is a picture too.</summary>
    [Fact]
    public void TheSameEmojiOnALaterPageBecomesAPictureToo( )
    {
        const int Emoji = 0x1F600;
        using var face = SKFontManager.Default.MatchCharacter( Emoji );
        using var font = face is null ? null : new SKFont( face, 24 );
        using var path = font?.GetGlyphPath( font.GetGlyph( Emoji ) );
        if ( face is null || path is not null )
        {
            Assert.Skip( "This machine has no colour emoji font." );
        }

        var style = Session.Create( ).Tools.StyleFor( Tool.Text );
        Scene Page( string name ) => Scene.Create( name ) with
        {
            Shapes = [new TextShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 20, 20 ), 0 ),
                Style = style,
                TextStyle = new( FontNames.Sans, 48, Halo: false ),
                Text = "\U0001F600"
            }]
        };

        PdfPage[] pages = [new( Page( "One" ), Backdrop.Live, new( Screen ) ),
            new( Page( "Two" ), Backdrop.Live, new( Screen ) )];

        var files = DocumentSvg.Render( pages, 1, _ => null, _ => null, ComposerTests.Font( ), TestContext.Current.CancellationToken );

        Assert.All( files, file => Assert.NotEmpty( Parse( file ).Descendants( Svg + "image" ) ) );
    }

    [Fact]
    public void EachPageMakesItsOwnFileAndReportsProgress( )
    {
        var first = Scene.Create( "One" ) with { Shapes = [ComposerTests.Box( 10, 10 )] };
        var second = Scene.Create( "Two" ) with { Shapes = [ComposerTests.Box( 200, 200 )] };
        var steps = new List<(int Done, int Total)>( );

        var files = DocumentSvg.Render( [Page( first ), Page( second )], 1, _ => null, _ => null, ComposerTests.Font( ), TestContext.Current.CancellationToken,
            progress: ( done, total ) => steps.Add( (done, total) ) );

        Assert.Equal( 2, files.Count );
        Assert.NotEqual( files[0], files[1] );
        Assert.Equal( [(1, 2), (2, 2)], steps );
    }

    /// <summary>
    /// Each picture goes after the last page that shows it, so pages that each show their own picture export under a budget that holds one
    /// picture's decoding at a time.
    /// </summary>
    [Fact]
    public void EachPictureGoesAfterTheLastPageThatShowsIt( )
    {
        var red = ScenePngBuilder.Image( 64, 64, PngColor.Rgba, ( _, _ ) => SKColors.Red );
        var blue = ScenePngBuilder.Image( 64, 64, PngColor.Rgba, ( _, _ ) => SKColors.Blue );
        var (redAsset, redShape) = Picture( red, 64, 64, new( 10, 10 ), new( 64, 64 ) );
        var (blueAsset, blueShape) = Picture( blue, 64, 64, new( 10, 10 ), new( 64, 64 ) );
        var pngs = new Dictionary<AssetId, ReadOnlyMemory<byte>> { [redAsset.Id] = red, [blueAsset.Id] = blue };
        var infos = new Dictionary<AssetId, AssetInfo> { [redAsset.Id] = redAsset, [blueAsset.Id] = blueAsset };
        PdfPage[] pages = [Page( Scene.Create( "Red" ) with { Shapes = [redShape] } ), Page( Scene.Create( "Blue" ) with { Shapes = [blueShape] } )];

        // One picture decoding holds three copies of its pixels and keeps one; a second decoding beside a kept picture needs four.
        const long OnePictureAtATime = 64 * 64 * 4 * 7 / 2;
        var files = DocumentSvg.Render( pages, 1, id => pngs.TryGetValue( id, out var png ) ? png : null, infos.GetValueOrDefault, ComposerTests.Font( ),
            TestContext.Current.CancellationToken, OnePictureAtATime );

        Assert.Equal( 2, files.Count );
        Assert.All( files, file => Assert.Single( Embedded( Parse( file ) ) ) );
    }

    [Fact]
    public void ACancelledExportStops( )
    {
        using var stop = new CancellationTokenSource( );
        stop.Cancel( );
        var scene = Scene.Create( "Stopped" ) with { Shapes = [ComposerTests.Box( 10, 10 )] };

        Assert.ThrowsAny<OperationCanceledException>( ( ) => DocumentSvg.Render( [Page( scene )], 1, _ => null, _ => null, ComposerTests.Font( ),
            stop.Token ) );
    }

    private static bool IsNear( SKColor pixel, SKColor color ) =>
        Math.Abs( pixel.Red - color.Red ) < 24 && Math.Abs( pixel.Green - color.Green ) < 24 && Math.Abs( pixel.Blue - color.Blue ) < 24;

    private static (AssetInfo Asset, ImageShape Shape) Picture( byte[] png, int width, int height, Point2 at, Size2 size )
    {
        var id = Convert.ToHexStringLower( System.Security.Cryptography.SHA256.HashData( png ) );
        var asset = new AssetInfo( new( id ), "image/png", width, height, png.Length );

        return (asset, new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Size = size,
            Placement = new( at, 0 ),
            Style = Session.Create( ).Tools.StyleFor( Tool.Image )
        });
    }

    private static IEnumerable<SKBitmap> Embedded( XElement xml ) => xml
        .Descendants( Svg + "image" )
        .Select( image => (image.Attribute( XLink + "href" ) ?? image.Attribute( "href" ))!.Value )
        .Select( link => SKBitmap.Decode( Convert.FromBase64String( link[(link.IndexOf( ',' ) + 1)..] ) ) );

    private static PdfPage Page( Scene scene ) => new( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new( Screen ) );

    private static XElement Render( PdfPage page ) => Parse( DocumentSvg.Render( [page], 1, _ => null, _ => null, ComposerTests.Font( ),
        TestContext.Current.CancellationToken )[0] );

    private static XElement Render( PdfPage page, byte[] png, AssetInfo asset ) => Parse( DocumentSvg.Render( [page], 1,
        id => id == asset.Id ? png : null, id => id == asset.Id ? asset : null, ComposerTests.Font( ), TestContext.Current.CancellationToken )[0] );

    private static XElement Parse( byte[] file )
    {
        Assert.False( file.AsSpan( ).StartsWith( Encoding.UTF8.Preamble ) );
        var text = Encoding.UTF8.GetString( file );

        Assert.DoesNotContain( "<?xml", text, StringComparison.Ordinal );

        return XElement.Parse( text );
    }

    [Fact]
    [Trait( "Category", "Measurement" )]
    public void MeasureSharedImagePages( )
    {
        using var bitmap = new SKBitmap( 640, 400, SKColorType.Bgra8888, SKAlphaType.Premul );
        var pixels = bitmap.GetPixelSpan( );
        new Random( 42 ).NextBytes( pixels );

        for ( var i = 3; i < pixels.Length; i += 4 )
        {
            pixels[i] = 255;
        }

        using var data = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        var png = data.ToArray( );
        var (asset, image) = Picture( png, 640, 400, default, Screen );
        var pages = new List<PdfPage>( );
        for ( var index = 0; index < 16; index++ )
        {
            var page = Scene.Create( $"Page {index}" ) with { Shapes = [image with { Id = ShapeId.New( ) }] };

            pages.Add( new( page, Backdrop.Live, new( Screen ) ) );
        }

        Measure( pages, _ => png, _ => asset );
    }

    private void Measure( List<PdfPage> pages, Func<AssetId, ReadOnlyMemory<byte>?> assets, Func<AssetId, AssetInfo?> metadata )
    {
        DocumentSvg.Render( [pages[0]], 1, assets, metadata );

        for ( var trial = 0; trial < 3; trial++ )
        {
            var start = Stopwatch.GetTimestamp( );
            var before = GC.GetAllocatedBytesForCurrentThread( );
            var result = DocumentSvg.Render( pages, 1, assets, metadata );
            var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;
            var elapsed = Stopwatch.GetElapsedTime( start );

            Assert.Equal( pages.Count, result.Count );
            output.WriteLine( $"Pages {result.Count}, SVG {result.Sum( file => file.Length )}, allocated {allocated}, {elapsed.TotalMilliseconds:F3} ms" );
        }
    }
}
