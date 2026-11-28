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
    [Fact]
    public void EachSceneIsAPageInOrderAtTheScreensSizeInPoints( )
    {
        var board = Scene.Create( "Board", new BoardBackground( Whiteboard ) ) with { Shapes = [ComposerTests.Box( 100, 100 )] };
        var desktop = Scene.Create( "Desktop", new TransparentBackground( ) ) with { Shapes = [ComposerTests.Box( 300, 200 )] };
        var empty = Scene.Create( "Empty", new BoardBackground( new( 12, 13, 16 ) ) );

        var pdf = Pdf( Render( [Page( board ), Page( desktop ), Page( empty )], "Three scenes" ) );

        Assert.StartsWith( "%PDF-", pdf.Text );
        Assert.Equal( [(1280f, 800f), (1280f, 800f), (1280f, 800f)], pdf.Pages );
        Assert.Contains( "/Title (Three scenes)", pdf.Text );
        Assert.Empty( pdf.Images );
    }

    /// <summary>
    /// A board's paper goes into its page: drawn as lines where it is sparse, and where it is dense, one small tile repeated over the page,
    /// so the file stays small however many dots the page shows.
    /// </summary>
    [Fact]
    public void APageShowsItsBoardsPaperAsLinesOrOneRepeatedTile( )
    {
        var page = Scene.Create( "Board" ) with { Shapes = [ComposerTests.Box( 100, 100 )] };

        PdfPage On( PaperKind kind, int spacing ) => new( page,
            Backdrop.Of( BoardLook.Solid( Whiteboard ) with { Paper = new( kind, spacing ) }, new InheritBackground( ) ), new Viewport( Screen ) );

        var plain = Render( [On( PaperKind.Plain, 40 )], "Plain" );
        var sparse = Render( [On( PaperKind.Grid, 200 )], "Sparse" );
        var dense = Render( [On( PaperKind.IsometricDots, 8 )], "Dense" );

        Assert.Empty( Pdf( sparse )
            .Images );

        Assert.True( sparse.Length > plain.Length, "Sparse paper is drawn as lines" );
        var tile = Assert.Single( Pdf( dense )
            .Images );

        Assert.True( tile.Item1 * tile.Item2 < 1280 * 800, "Dense paper is one tile, smaller than the page" );
        Assert.True( dense.Length < 64 * 1024, $"Dense paper keeps the file small: {dense.Length} bytes" );

        // PDF readers composite the paper over its board: baking raster-rounded dots into the tile changes their pixels.
        Assert.Contains( "/SMask", Encoding.Latin1.GetString( dense ) );
    }

    /// <summary>A frozen desktop is the screen's, not the scene's: a transparent page has no backdrop.</summary>
    [Fact]
    public void ATransparentPageLeavesOutTheFrozenDesktop( )
    {
        var desktop = Scene.Create( "Desktop", new TransparentBackground( ) ) with { Shapes = [ComposerTests.Box( 300, 200 )] };
        var frozen = new AssetId( new string( 'f', 64 ) );
        var png = ScenePngBuilder.Image( 1280, 800, PngColor.Rgba, ( _, _ ) => new( 30, 90, 160 ) );

        var page = new PdfPage( desktop, Backdrop.Of( BoardLook.Transparent, desktop.Background ), new Viewport( Screen ) { Frozen = new( frozen, true ) } );
        var bytes = DocumentPdf.Render( [page], "Desktop", 1, id => id == frozen ? png : null, _ => null, DateTimeOffset.UnixEpoch,
            ComposerTests.Font( ), TestContext.Current.CancellationToken );

        Assert.Empty( Pdf( bytes )
            .Images );
    }

    [Fact]
    public void ABoardPageShowsTheBoardWhereItWasMovedTo( )
    {
        var board = Scene.Create( "Board", new BoardBackground( Whiteboard ) ) with { Shapes = [ComposerTests.Box( 700, 500 )] };

        var area = Area( new( board, Backdrop.Of( BoardLook.Transparent, board.Background ), new Viewport( Screen ) { Offset = new( 500, 300 ) } ) );

        Assert.Equal( Screen, area.Size );
        Assert.Equal( new Vector2( 500, 300 ), area.Offset );
    }

    [Fact]
    public void ABoardPageGrowsToTakeInWhatIsDrawnBeyondTheScreen( )
    {
        var beyond = ComposerTests.Box( 2000, -300 );
        var board = Scene.Create( "Board", new BoardBackground( Whiteboard ) ) with { Shapes = [ComposerTests.Box( 100, 100 ), beyond] };
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        var drawn = painter.PaintedBounds( beyond );

        var area = Area( new( board, Backdrop.Of( BoardLook.Transparent, board.Background ), new Viewport( Screen ) ) );

        var top = MathF.Floor( drawn.Top - DocumentPdf.Margin );
        Assert.Equal( new Vector2( 0, top ), area.Offset );
        Assert.Equal( new Size2( MathF.Ceiling( drawn.Right + DocumentPdf.Margin ), 800 - top ), area.Size );
        Assert.Equal( [(area.Size.Width, area.Size.Height)], Pdf( Render( [Page( board )], "Grown" ) )
            .Pages );
    }

    /// <summary>A transparent or image scene stays over what it annotates: its page is the screen, whatever is drawn beyond it.</summary>
    [Fact]
    public void ATransparentPageKeepsTheScreensArea( )
    {
        var desktop = Scene.Create( "Desktop", new TransparentBackground( ) ) with { Shapes = [ComposerTests.Box( 2000, 100 )] };

        var area = Area( new( desktop, Backdrop.Of( BoardLook.Transparent, desktop.Background ), new Viewport( Screen ) ) );

        Assert.Equal( Screen, area.Size );
        Assert.Equal( default, area.Offset );
    }

    [Fact]
    public void APageLargerThanReadersAcceptIsScaledToFit( )
    {
        var board = Scene.Create( "Board", new BoardBackground( Whiteboard ) ) with { Shapes = [ComposerTests.Box( 40_000, 100 )] };

        var (width, height) = Assert.Single( Pdf( Render( [Page( board )], "Wide" ) )
            .Pages );

        Assert.Equal( DocumentPdf.MaxSide, width, 0.01f );
        Assert.InRange( height, 800 * DocumentPdf.MaxSide / 40_100, 800 * DocumentPdf.MaxSide / 40_000 );
    }

    /// <summary>The text under a black-out stays out of the file: the page is one lossless picture, with no font, and so no text, in it.</summary>
    [Fact]
    public void ARedactedSceneIsAPictureSoNothingItCoversSurvives( )
    {
        var secret = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 200, 200 ), 0 ),
            Text = "SECRET",
            TextStyle = new( "Sans", 32 ),
            Style = ComposerTests.Box( 0, 0 )
                .Style
        };

        var cover = Cover( new( 180, 170 ), new( 300, 80 ) );
        var open = Scene.Create( "Open", new BoardBackground( Whiteboard ) ) with { Shapes = [secret] };

        var plain = Pdf( Render( [Page( open )], "Open", rasterScale: 2 ) );
        var redacted = Pdf( Render( [Page( open with { Shapes = [secret, cover] } )], "Redacted", rasterScale: 2 ) );

        Assert.True( plain.Fonts );
        Assert.Empty( plain.Images );
        Assert.False( redacted.Fonts );
        Assert.Equal( [(2560, 1600, "/FlateDecode")], redacted.Images );
        Assert.Equal( [(1280f, 800f)], redacted.Pages );
    }

    /// <summary>A cropped image keeps only its crop in the file, losslessly; what the crop cut away is not hidden in it.</summary>
    [Fact]
    public void ACroppedImageEmbedsOnlyItsCropLosslessly( )
    {
        var png = ScenePngBuilder.Image( 400, 200, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, 70 ) );
        var asset = new AssetInfo( new( new string( 'a', 64 ) ), "image/png", 400, 200, png.Length );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Size = new( 200, 200 ),
            Crop = new( 0, 0, 200, 200 ),
            Placement = new( new( 300, 250 ), 0 ),
            Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Image )
        };

        var board = Scene.Create( "Board", new BoardBackground( Whiteboard ) ) with { Shapes = [image] };

        var bytes = DocumentPdf.Render( [Page( board )], "Cropped", 1, id => id == asset.Id ? png : null, id => id == asset.Id ? asset : null,
            DateTimeOffset.UnixEpoch, ComposerTests.Font( ), TestContext.Current.CancellationToken );

        Assert.Equal( [(200, 200, "/FlateDecode")], Pdf( bytes )
            .Images );
    }

    [Fact]
    public void AnImageScenesPageHasItsPicture( )
    {
        var png = ScenePngBuilder.Image( 640, 400, PngColor.Rgba, ( x, _ ) => new( ( byte ) x, 120, 40 ) );
        var asset = new AssetId( new string( 'c', 64 ) );
        var picture = Scene.Create( "Picture", new ImageBackground( asset, ImageFit.Contain ) { Frame = new( 0, 0, 1280, 800 ) } );

        var bytes = DocumentPdf.Render( [Page( picture )], "Picture", 1, id => id == asset ? png : null, _ => null, DateTimeOffset.UnixEpoch,
            ComposerTests.Font( ), TestContext.Current.CancellationToken );

        Assert.Equal( [(640, 400, "/FlateDecode")], Pdf( bytes )
            .Images );
    }

    /// <summary>A crop that cuts away one column keeps that column out of the file, where the PDF backend kept the whole image behind a clip.</summary>
    [Fact]
    public void ACropOfOneColumnLeavesThatColumnOut( )
    {
        var png = ScenePngBuilder.Image( 11, 11, PngColor.Rgba, ( x, y ) => x == 0 ? new( 255, 0, 0 ) : new( ( byte ) (x * 20), ( byte ) (y * 20), 70 ) );

        // Turned and drawn ten times its size, where the PDF backend kept the whole image behind a clip.
        var (asset, shape) = ImageObject( png, 11, 11, new( 300, 250 ), new( 100, 110 ) );
        var board = Scene.Create( "Board", new BoardBackground( Whiteboard ) ) with
        {
            Shapes = [shape with { Crop = new( 1, 0, 11, 11 ), Placement = shape.Placement with { Rotation = 0.3f } }]
        };

        Assert.Equal( [(10, 11, "/FlateDecode")], Pdf( RenderWith( board, asset, png ) )
            .Images );
    }

    /// <summary>The document cuts a crop from its image itself, whatever the draw, rather than trusting the PDF backend to leave the rest out.</summary>
    [Fact]
    public void ACropIsCutFromItsImageWhateverTheDraw( )
    {
        using var images = new PdfImages( _ => null, TestContext.Current.CancellationToken ) { Page = SKRect.Create( 1000, 1000 ) };
        using var pixels = new SKBitmap( 11, 11 );
        using var image = SKImage.FromBitmap( pixels );

        var piece = Assert.NotNull( images.Visible( image, new SKRect( 1, 0, 11, 11 ), SKRect.Create( 100, 100, 100, 110 ),
            SKMatrix.CreateRotationDegrees( 17 ) ) );

        Assert.Equal( (10, 11), (piece.Image.Width, piece.Image.Height) );
        Assert.Equal( new SKRect( 0, 0, 10, 11 ), piece.Source );
    }

    /// <summary>
    /// A crop keeps exactly its texels wherever and however small it is drawn under the PDF's density transform: float error rounded a
    /// crop of 100 of 101 columns outwards, and the cut-away column went into the file.
    /// </summary>
    [Fact]
    public void ACropKeepsExactlyItsTexelsWhereverItIsDrawn( )
    {
        using var images = new PdfImages( _ => null, TestContext.Current.CancellationToken ) { Page = SKRect.Create( 10_000, 10_000 ) };
        using var pixels = new SKBitmap( 101, 10 );
        using var image = SKImage.FromBitmap( pixels );
        var density = SKMatrix.CreateScale( 1 / 3f, 1 / 3f );

        for ( var x = 0f; x < 400; x += 7.37f )
        {
            for ( var width = 20f; width < 140; width += 3.13f )
            {
                var piece = images.Visible( image, new SKRect( 0, 0, 100, 10 ), SKRect.Create( x, x / 2, width, width / 10 ), density );
                Assert.True( piece?.Image.Width == 100, $"Drawn {width} wide at {x}, the crop kept {piece?.Image.Width} columns" );
            }
        }
    }

    /// <summary>
    /// A page cut keeps one texel beyond the page, inside the crop, for the viewer's filter at the page's edge; a crop's own edge never
    /// gets one.
    /// </summary>
    [Fact]
    public void APageCutKeepsOneTexelForTheFilterButACropEdgeNone( )
    {
        using var images = new PdfImages( _ => null, TestContext.Current.CancellationToken ) { Page = SKRect.Create( 102, 100 ) };
        using var pixels = new SKBitmap( 8, 1 );
        using var image = SKImage.FromBitmap( pixels );

        var cut = Assert.NotNull( images.Visible( image, SKRect.Create( 8, 1 ), SKRect.Create( 100, 0, 8, 1 ), SKMatrix.Identity ) );
        var cropped = Assert.NotNull( images.Visible( image, SKRect.Create( 2, 1 ), SKRect.Create( 0, 0, 2, 1 ), SKMatrix.Identity ) );

        Assert.Equal( 3, cut.Image.Width );
        Assert.Equal( new SKRect( 0, 0, 3, 1 ), cut.Source );
        Assert.Equal( new SKRect( 100, 0, 103, 1 ), cut.Destination );
        Assert.Equal( new SKRect( 100, 0, 102, 1 ), cut.Clip );
        Assert.Equal( 2, cropped.Image.Width );
    }

    /// <summary>An image is let go after the last page that shows it, and decoded pixels past the budget refuse the export.</summary>
    [Fact]
    public void ImagesGoAfterTheirLastPageAndStayUnderTheBudget( )
    {
        var png = ScenePngBuilder.Image( 64, 64, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, 90 ) );
        var asset = new AssetId( new string( 'a', 64 ) );
        using var images = new PdfImages( _ => png, TestContext.Current.CancellationToken, budget: 64 * 64 * 4 * 3 );
        var first = images.Decoded( asset )!.UniqueId;

        Assert.Throws<InvalidOperationException>( ( ) => images.Decoded( new AssetId( new string( 'b', 64 ) ) ) );
        images.Retire( [asset] );

        Assert.NotEqual( first, images.Decoded( asset )!.UniqueId );
    }

    /// <summary>A scene's picture framed wider than the page keeps only the part the page shows.</summary>
    [Fact]
    public void APictureReachingPastThePageKeepsOnlyWhatThePageShows( )
    {
        var png = ScenePngBuilder.Image( 2560, 800, PngColor.Rgba, ( x, _ ) => new( ( byte ) (x % 256), 120, 40 ) );
        var asset = new AssetInfo( new( new string( 'e', 64 ) ), "image/png", 2560, 800, png.Length );
        var picture = Scene.Create( "Picture", new ImageBackground( asset.Id, ImageFit.Contain ) { Frame = new( 0, 0, 2560, 800 ) } );

        var (width, height, _) = Assert.Single( Pdf( RenderWith( picture, asset, png ) )
            .Images );

        Assert.InRange( width, 1280, 1281 );
        Assert.Equal( 800, height );
    }

    /// <summary>An upright image half off the page keeps only the half on it.</summary>
    [Fact]
    public void AnImageHalfOffThePageKeepsOnlyTheHalfOnIt( )
    {
        var png = ScenePngBuilder.Image( 400, 200, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, 70 ) );
        var (asset, shape) = ImageObject( png, 400, 200, new( 1080, 100 ), new( 400, 200 ) );
        var desktop = Scene.Create( "Desktop", new TransparentBackground( ) ) with { Shapes = [shape] };

        var (width, height, _) = Assert.Single( Pdf( RenderWith( desktop, asset, png ) )
            .Images );

        Assert.Equal( 201, width );
        Assert.Equal( 200, height );
    }

    [Theory]
    [InlineData( false, 101, 200 )]
    [InlineData( true, 1080, 600 )]
    public void PaperMarginsKeepHiddenImagePixelsOutOfVectorAndPicturePages( bool rotated, int expectedWidth, int expectedHeight )
    {
        var png = ScenePngBuilder.Image( 400, 200, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, 70 ) );
        var (asset, shape) = ImageObject( png, 400, 200, new( 980, 100 ), new( 400, 200 ) );
        var scene = Scene.Create( "Image", new BoardBackground( Whiteboard ) ) with
        {
            Shapes = [shape with { Placement = shape.Placement with { Rotation = rotated ? .3f : 0 } }]
        };

        var options = PdfExportOptions.From( new( )
        {
            PageSize = SharpMarker.Config.PdfPageSize.Custom,
            CustomWidth = 1280,
            CustomHeight = 800,
            PageMargin = 100,
            Labels = true
        } );

        var bytes = DocumentPdf.Render( [Page( scene )], "Margins", 1, id => id == asset.Id ? png : null, id => id == asset.Id ? asset : null,
            DateTimeOffset.UnixEpoch, ComposerTests.Font( ), TestContext.Current.CancellationToken, options: options );

        var (width, height, _) = Assert.Single( Pdf( bytes )
            .Images );

        Assert.Equal( (expectedWidth, expectedHeight), (width, height) );
        Assert.True( Pdf( bytes )
            .Fonts, "The label stays vector on either path" );
    }

    /// <summary>
    /// The texel kept past each page cut reaches the file: the PDF backend cut a piece drawn by a source within it again to whole texels,
    /// and dropped them.
    /// </summary>
    [Fact]
    public void AnImageCutAtBothSidesKeepsATexelPastEachCut( )
    {
        var png = ScenePngBuilder.Image( 2000, 100, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, 70 ) );
        var (asset, shape) = ImageObject( png, 2000, 100, new( -360, 100 ), new( 2000, 100 ) );
        var desktop = Scene.Create( "Desktop", new TransparentBackground( ) ) with { Shapes = [shape] };

        var (width, height, _) = Assert.Single( Pdf( RenderWith( desktop, asset, png ) )
            .Images );

        Assert.Equal( 1282, width );
        Assert.Equal( 100, height );
    }
}
