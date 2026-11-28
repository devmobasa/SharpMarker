using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed partial class DocumentPdfTests
{
    /// <summary>
    /// A page whose size the PDF rounds cuts its images where the PDF's page ends: one 100.1 points wide is 100 in the file, so an image
    /// drawn from 96 points keeps four points of columns and the texel past the cut.
    /// </summary>
    [Fact]
    public void AFractionalPageCutsItsImagesWhereThePdfsPageEnds( )
    {
        var png = ScenePngBuilder.Image( 800, 10, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, 70 ) );
        var (asset, shape) = ImageObject( png, 800, 10, new( 96, 10 ), new( 8, 1 ) );
        var desktop = Scene.Create( "Desktop", new TransparentBackground( ) ) with { Shapes = [shape] };

        var page = new PdfPage( desktop, Backdrop.Of( BoardLook.Transparent, desktop.Background ), new Viewport( new( 100.1f, 50 ) ) );
        var pdf = Pdf( DocumentPdf.Render( [page], "Fractional", 1, id => id == asset.Id ? png : null, id => id == asset.Id ? asset : null,
            DateTimeOffset.UnixEpoch, ComposerTests.Font( ), TestContext.Current.CancellationToken ) );

        Assert.Equal( [(100f, 50f)], pdf.Pages );
        Assert.Equal( 401, Assert.Single( pdf.Images )
            .Width );
    }

    /// <summary>A page drawn as a picture borrows the document's images, so an image it shares with other pages is decoded once.</summary>
    [Fact]
    public void APicturePageBorrowsTheDocumentsImages( )
    {
        var png = ScenePngBuilder.Image( 64, 64, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, 90 ) );
        var (asset, shape) = ImageObject( png, 64, 64, new( 100, 100 ), new( 64, 64 ) );
        var cover = Cover( new( 400, 400 ), new( 30, 30 ) );
        var open = Scene.Create( "Open", new BoardBackground( Whiteboard ) ) with { Shapes = [shape] };
        var reads = 0;

        DocumentPdf.Render( [Page( open ), Page( open with { Shapes = [shape, cover] } ), Page( open )], "Shared", 1, id =>
        {
            reads++;

            return id == asset.Id ? png : null;
        }, id => id == asset.Id ? asset : null, DateTimeOffset.UnixEpoch, ComposerTests.Font( ), TestContext.Current.CancellationToken );

        Assert.Equal( 1, reads );
    }

    /// <summary>
    /// A rotated image is measured against the page as the PDF has it: a board scaled to fit is 3.39 points high, which the PDF rounds to
    /// 3.33, and an image reaching 3.37 points down passes it, so the page is a picture and the image is not embedded whole.
    /// </summary>
    [Fact]
    public void ARotatedImagePastThePageThePdfRoundedMakesThePageAPicture( )
    {
        var png = ScenePngBuilder.Image( 400, 200, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, 70 ) );
        var (asset, shape) = ImageObject( png, 400, 200, new( 100, 785 ), new( 20, 10 ) );
        var board = Scene.Create( "Board", new BoardBackground( Whiteboard ) ) with
        {
            Shapes = [ComposerTests.Box( 3_400_000, 100 ), shape with { Placement = shape.Placement with { Rotation = 0.1f } }]
        };

        var pdf = Pdf( RenderWith( board, asset, png ) );

        Assert.DoesNotContain( (400, 200), pdf.Images.Select( image => (image.Width, image.Height) ) );
        Assert.Single( pdf.Images );
    }

    /// <summary>
    /// A picture page's rasters count against the images' budget while they live: with little left the picture is drawn smaller, and with
    /// too little for the smallest one the export is refused.
    /// </summary>
    [Fact]
    public void APicturePageHoldsItsRastersAgainstTheBudget( )
    {
        var png = ScenePngBuilder.Image( 64, 64, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, 90 ) );
        var (asset, shape) = ImageObject( png, 64, 64, new( 100, 100 ), new( 64, 64 ) );
        var cover = Cover( new( 400, 400 ), new( 30, 30 ) );
        var redacted = Scene.Create( "Redacted", new BoardBackground( Whiteboard ) ) with { Shapes = [shape, cover] };

        byte[] Render( long budget ) => DocumentPdf.Render( [Page( redacted )], "Budget", 1, id => id == asset.Id ? png : null,
            id => id == asset.Id ? asset : null, DateTimeOffset.UnixEpoch, ComposerTests.Font( ), TestContext.Current.CancellationToken, budget );

        var (width, height, _) = Assert.Single( Pdf( Render( 64 * 64 * 4 + 40_000 ) )
            .Images );

        Assert.InRange( width * height * 20, 1, 40_000 );
        Assert.Throws<InvalidOperationException>( ( ) => Render( 64 * 64 * 4 + 8 ) );
    }

    /// <summary>
    /// An image is admitted for its decode's peak, three copies of its pixels, before anything is decoded, and only the copy kept stays
    /// charged; one refused leaves the budget as it was.
    /// </summary>
    [Fact]
    public void AnImageIsAdmittedForItsDecodesPeakBeforeItIsDecoded( )
    {
        var png = ScenePngBuilder.Image( 64, 64, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, 90 ) );
        var asset = new AssetId( new string( 'a', 64 ) );
        const long Pixels = 64 * 64 * 4;
        using var tight = new PdfImages( _ => png, TestContext.Current.CancellationToken, budget: Pixels * 3 - 1 );
        using var enough = new PdfImages( _ => png, TestContext.Current.CancellationToken, budget: Pixels * 3 );

        Assert.Throws<InvalidOperationException>( ( ) => tight.Decoded( asset ) );
        Assert.Equal( Pixels * 3 - 1, tight.Available );
        Assert.NotNull( enough.Decoded( asset ) );
        Assert.Equal( Pixels * 2, enough.Available );
    }

    /// <summary>
    /// A blur's filter buffers count against the budget with the picture's rasters: under the same budget a blurred page is drawn smaller
    /// than one blacked out, and both fit.
    /// </summary>
    [Fact]
    public void APicturePageHoldsItsFilterBuffersAgainstTheBudget( )
    {
        const long Budget = 2_000_000;

        (int Width, int Height) Picture( RedactionShape cover )
        {
            var scene = Scene.Create( "Redacted", new BoardBackground( Whiteboard ) ) with { Shapes = [ComposerTests.Box( 100, 100 ), cover] };
            var (width, height, _) = Assert.Single( Pdf( DocumentPdf.Render( [Page( scene )], "Filters", 1, _ => null, _ => null, DateTimeOffset.UnixEpoch,
                    ComposerTests.Font( ), TestContext.Current.CancellationToken, Budget ) )
                .Images );

            return (width, height);
        }

        var blurred = Cover( new( 300, 200 ), new( 600, 400 ), RedactionMode.Blur );
        var blur = Picture( blurred );
        var blackout = Picture( Cover( new( 300, 200 ), new( 600, 400 ) ) );

        Assert.InRange( ( long ) blur.Width * blur.Height * 20 + RedactionFilter.FilterBytes( blurred, blur.Width / 1280f ), 1, Budget );
        Assert.InRange( ( long ) blackout.Width * blackout.Height * 20, 1, Budget );
        Assert.True( blur.Width < blackout.Width, $"The blurred page is {blur.Width} wide, the blacked-out one {blackout.Width}" );
    }

    /// <summary>
    /// The picture's whole pixels must fit, not the estimate: with 30,100 bytes a 1280 × 800 page estimated 49 × 31, which needs 30,380; it is
    /// drawn narrower instead of refused.
    /// </summary>
    [Fact]
    public void APicturesWholePixelsAreFittedToTheBudget( )
    {
        var scene = Scene.Create( "Redacted", new BoardBackground( Whiteboard ) ) with { Shapes = [Cover( new( 400, 400 ), new( 30, 30 ) )] };

        var (width, height, _) = Assert.Single( Pdf( DocumentPdf.Render( [Page( scene )], "Fitted", 1, _ => null, _ => null, DateTimeOffset.UnixEpoch,
                ComposerTests.Font( ), TestContext.Current.CancellationToken, 30_100 ) )
            .Images );

        Assert.InRange( width * height * 20, 1, 30_100 );
    }

    /// <summary>
    /// Skia writes each piece through a copy of its pixels, which the budget holds while it does: three crops of one image need the image,
    /// their pieces and the copy of the last one at once, and a byte less refuses the export.
    /// </summary>
    [Fact]
    public void WritingAPieceHoldsItsCopyAgainstTheBudget( )
    {
        var png = ScenePngBuilder.Image( 64, 64, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, 90 ) );
        var (asset, shape) = ImageObject( png, 64, 64, new( 100, 100 ), new( 64, 64 ) );
        var board = Scene.Create( "Crops", new BoardBackground( Whiteboard ) ) with
        {
            Shapes =
            [
                shape with { Id = ShapeId.New( ), Crop = new( 0, 0, 63, 64 ) },
                shape with { Id = ShapeId.New( ), Crop = new( 0, 0, 62, 64 ), Placement = new( new( 300, 100 ), 0 ) },
                shape with { Id = ShapeId.New( ), Crop = new( 0, 0, 61, 64 ), Placement = new( new( 500, 100 ), 0 ) }
            ]
        };

        byte[] Render( long budget ) => DocumentPdf.Render( [Page( board )], "Crops", 1, id => id == asset.Id ? png : null, id => id == asset.Id ? asset : null,
            DateTimeOffset.UnixEpoch, ComposerTests.Font( ), TestContext.Current.CancellationToken, budget );

        // The image, its three pieces, and the last piece's copy as Skia writes it.
        const long Needed = 64 * 64 * 4 + (63 + 62 + 61) * 64 * 4 + 61 * 64 * 4;

        Assert.Equal( 3, Pdf( Render( Needed ) )
            .Images.Length );

        Assert.Throws<InvalidOperationException>( ( ) => Render( Needed - 1 ) );
    }

    /// <summary>A rotated image reaching past the page cannot be cut to it upright, so its page is one picture with no image of its own.</summary>
    [Fact]
    public void ARotatedImageReachingPastThePageMakesThePageAPicture( )
    {
        var png = ScenePngBuilder.Image( 400, 200, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, 70 ) );
        var (asset, shape) = ImageObject( png, 400, 200, new( 1100, 100 ), new( 400, 200 ) );
        var board = Scene.Create( "Desktop", new TransparentBackground( ) ) with
        {
            Shapes = [shape with { Placement = shape.Placement with { Rotation = 0.5f } }]
        };

        Assert.Equal( [1280], Pdf( RenderWith( board, asset, png ) )
            .Images.Select( image => image.Width ) );
    }

    /// <summary>A picture several pages show goes into the file once, not once a page.</summary>
    [Fact]
    public void APictureSharedByPagesIsEmbeddedOnce( )
    {
        var png = ScenePngBuilder.Image( 256, 256, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, 90 ) );
        var asset = new AssetInfo( new( new string( 'f', 64 ) ), "image/png", 256, 256, png.Length );
        var picture = Scene.Create( "Picture", new ImageBackground( asset.Id, ImageFit.Contain ) { Frame = new( 0, 0, 800, 800 ) } );

        var bytes = DocumentPdf.Render( [.. Enumerable.Repeat( Page( picture ), 10 )], "Shared", 1, id => id == asset.Id ? png : null,
            id => id == asset.Id ? asset : null, DateTimeOffset.UnixEpoch, ComposerTests.Font( ), TestContext.Current.CancellationToken );

        Assert.Single( Pdf( bytes )
            .Images );

        Assert.Equal( 10, Pdf( bytes )
            .Pages.Length );
    }

    [Fact]
    public void ACanceledExportStopsWithoutAFile( )
    {
        using var stop = new CancellationTokenSource( );
        stop.Cancel( );
        var board = Scene.Create( "Board", new BoardBackground( Whiteboard ) ) with { Shapes = [ComposerTests.Box( 100, 100 )] };

        Assert.ThrowsAny<OperationCanceledException>( ( ) => DocumentPdf.Render( [Page( board )], "Stopped", 1, _ => null, _ => null, DateTimeOffset.UnixEpoch,
            ComposerTests.Font( ), stop.Token ) );
    }

    private static PdfPage Page( Scene scene ) => new( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new Viewport( Screen ) );

    private static RedactionShape Cover( Point2 at, Size2 size, RedactionMode mode = RedactionMode.BlackOut ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( at, 0 ),
        Style = Session
            .Create( )
            .Tools.StyleFor( Tool.Pen ),
        Area = new( RedactionAreaKind.Rectangle, size ),
        Mode = mode
    };

    private static (AssetInfo Asset, ImageShape Shape) ImageObject( byte[] png, int width, int height, Point2 at, Size2 size )
    {
        var asset = new AssetInfo( new( Convert.ToHexStringLower( System.Security.Cryptography.SHA256.HashData( png ) ) ), "image/png", width, height,
            png.Length );

        return (asset, new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Size = size,
            Placement = new( at, 0 ),
            Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Image )
        });
    }

    private static byte[] RenderWith( Scene scene, AssetInfo asset, byte[] png ) => DocumentPdf.Render( [Page( scene )], scene.Name, 1,
        id => id == asset.Id ? png : null, id => id == asset.Id ? asset : null, DateTimeOffset.UnixEpoch, ComposerTests.Font( ),
        TestContext.Current.CancellationToken );

    private static byte[] Render( ImmutableArray<PdfPage> pages, string title, float rasterScale = 1 ) => DocumentPdf.Render( pages, title, rasterScale,
        _ => null, _ => null, DateTimeOffset.UnixEpoch, ComposerTests.Font( ), TestContext.Current.CancellationToken );

    private static Viewport Area( PdfPage page )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );

        return DocumentPdf.Area( page, painter );
    }

    private static PdfText Pdf( byte[] bytes ) => new( Encoding.Latin1.GetString( bytes ) );
}
