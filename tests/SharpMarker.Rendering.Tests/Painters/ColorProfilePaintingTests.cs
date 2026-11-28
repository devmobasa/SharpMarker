using System.Collections.Immutable;
using System.IO.Compression;
using System.Text;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The renderer shows the drawing in the colour profile it is given: Print paints a blackboard as paper and its chalk as ink, a change of
/// profile repaints at once, and the overlay's controls and images keep their own colours. Exports paint in the profile they are given.
/// </summary>
public sealed class ColorProfilePaintingTests
{
    private static readonly Rgba Blackboard = new( 12, 13, 16 );

    private static readonly Rgba Chalk = new( 255, 255, 255 );

    [Fact]
    public void PrintPaintsABlackboardAsPaperAndItsChalkAsInk( )
    {
        using var pixels = Paint( InkColors.Print, [ComposerTests.Box( 100, 100, Chalk )] );

        Assert.Equal( new SKColor( 255, 255, 255 ), pixels.GetPixel( 300, 250 ) );
        Assert.True( Brightness( pixels.GetPixel( 130, 120 ) ) < 30, $"Chalk printed as {pixels.GetPixel( 130, 120 )}" );
    }

    /// <summary>A diagnostic snapshot shows the profile the canvas shows, so proofs compare against what is on screen.</summary>
    [Fact]
    public void ADiagnosticSnapshotShowsTheProfile( )
    {
        var frame = ComposerTests.Frame( [ComposerTests.Box( 100, 100, Chalk )], background: new BoardBackground( Blackboard ) );

        using var printed = SKBitmap.Decode( FrameInspection.Snapshot( frame, new( new( 400, 300 ) ), 1, _ => null, InkColors.Print ) );
        using var drawn = SKBitmap.Decode( FrameInspection.Snapshot( frame, new( new( 400, 300 ) ), 1, _ => null ) );

        Assert.Equal( new SKColor( 255, 255, 255 ), printed.GetPixel( 300, 250 ) );
        Assert.Equal( new SKColor( 12, 13, 16 ), drawn.GetPixel( 300, 250 ) );
    }

    /// <summary>The same composer repaints everything once the profile changes, with no other change asking for it.</summary>
    [Fact]
    public void ChangingTheProfileRepaintsTheWholeFrame( )
    {
        var colors = InkColors.AsDrawn;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, colors: ( ) => colors );
        using var pixels = ComposerTests.Target( );
        var frame = ComposerTests.Frame( [ComposerTests.Box( 100, 100, Chalk )], background: new BoardBackground( Blackboard ) );
        composer.Render( pixels, frame, new( new( 400, 300 ) ) );
        Assert.Equal( new SKColor( 12, 13, 16 ), pixels.GetPixel( 300, 250 ) );

        colors = InkColors.Print;
        composer.Render( pixels, frame, new( new( 400, 300 ) ) );

        Assert.Equal( new SKColor( 255, 255, 255 ), pixels.GetPixel( 300, 250 ) );
        Assert.True( Brightness( pixels.GetPixel( 130, 120 ) ) < 30 );
    }

    /// <summary>High contrast leaves a whiteboard as it is, so only the ink changes: the cached document is repainted all the same.</summary>
    [Fact]
    public void ChangingTheProfileRepaintsInkOnABoardThatStaysTheSame( )
    {
        var colors = InkColors.AsDrawn;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, colors: ( ) => colors );
        using var pixels = ComposerTests.Target( );
        var frame = ComposerTests.Frame( [ComposerTests.Box( 100, 100, new Rgba( 255, 214, 10 ) )], background: new BoardBackground( new( 248, 249, 252 ) ) );
        composer.Render( pixels, frame, new( new( 400, 300 ) ) );
        var drawn = pixels.GetPixel( 130, 120 );

        colors = InkColors.HighContrast;
        composer.Render( pixels, frame, new( new( 400, 300 ) ) );

        Assert.True( Brightness( pixels.GetPixel( 130, 120 ) ) < Brightness( drawn ) - 60, $"{pixels.GetPixel( 130, 120 )} after {drawn}" );
        Assert.Equal( new SKColor( 248, 249, 252 ), pixels.GetPixel( 300, 250 ) );
    }

    /// <summary>On paper a highlighter is as translucent as drawn: the dark board that doubled it is not shown.</summary>
    [Fact]
    public void APrintedHighlighterIsNotDoubledForTheBoardItWasDrawnOn( )
    {
        var yellow = new Rgba( 255, 214, 10 );
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, 150 ), 0 ),
            Points = [new( 0, 0 ), new( 200, 0 )],
            Kind = StrokeKind.Highlighter,
            Style = Session
                    .Create( )
                    .Tools.StyleFor( Tool.Highlighter ) with
            {
                Stroke = yellow,
                Width = 20,
                Opacity = 0.35f
            }
        };

        using var pixels = Paint( InkColors.Print, [stroke] );

        var painted = pixels.GetPixel( 200, 150 );
        Assert.InRange( painted.Blue, Blend( yellow.B, 255, 0.35f ) - 3, Blend( yellow.B, 255, 0.35f ) + 3 );
    }

    [Fact]
    public void TheOverlaysControlsAndImagesKeepTheirColours( )
    {
        var png = ScenePngBuilder.Image( 100, 100, PngColor.Rgba, ( x, y ) => new( ( byte ) (x * 2), ( byte ) (y * 2), 200 ) );
        var asset = new AssetInfo( new( new string( 'c', 64 ) ), "image/png", 100, 100, png.Length );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Size = new( 100, 100 ),
            Placement = new( new( 250, 40 ), 0 ),
            Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Image )
        };

        var status = new DisplayNode( new( NodeLayer.Chrome, TestNodeNames.Status, 0 ),
            new( 0, 272, 400, 300 ), NodeSpace.Screen, new StatusVisual( "Pen · 6 px", null ) );

        using var normal = Paint( InkColors.AsDrawn, [image], status, png );
        using var print = Paint( InkColors.Print, [image], status, png );

        Assert.Equal( normal.GetPixel( 300, 90 ), print.GetPixel( 300, 90 ) );
        for ( var x = 8; x < 120; x += 4 )
        {
            Assert.Equal( normal.GetPixel( x, 286 ), print.GetPixel( x, 286 ) );
        }
    }

    /// <summary>The caret takes its text's colour as shown, so white chalk's caret prints black on paper like its text.</summary>
    [Fact]
    public void TheCaretFollowsItsTextsColourAsShown( )
    {
        var style = ComposerTests.Box( 0, 0, Chalk ).Style;

        var caret = new DisplayNode( new( NodeLayer.Chrome, "caret", 0 ), new( 100, 100, 110, 160 ), NodeSpace.Screen,
            new TextCaretVisual( Affine2.Identity, new( 105, 100 ), 60, true, "", new( "Sans", 40 ),
                style with { Width = 6 } ) );

        using var print = Paint( InkColors.Print, [], caret );

        Assert.True( Brightness( print.GetPixel( 105, 130 ) ) < 60, $"The caret printed as {print.GetPixel( 105, 130 )}" );
    }

    /// <summary>White text on a black card stays white in Print: the text is set apart from its card, not darkened onto it.</summary>
    [Fact]
    public void TextOnACardStaysReadableInPrint( )
    {
        var label = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 60, 80 ), 0 ),
            Text = "LABEL",
            TextStyle = new( "Sans", 48, 700, Background: new Rgba( 0, 0, 0 ) ),
            Style = ComposerTests.Box( 0, 0, Chalk )
                .Style
        };

        using var print = Paint( InkColors.Print, [label] );

        var bright = 0;
        for ( var x = 66; x < 140; x++ )
        {
            bright += Brightness( print.GetPixel( x, 112 ) ) > 200 ? 1 : 0;
        }

        Assert.True( bright > 10, "The label's white text vanished into its black card" );
    }

    /// <summary>In Print the margin round an image scene's picture is paper, as a board is.</summary>
    [Fact]
    public void PrintShowsAnImageScenesMarginAsPaper( )
    {
        var png = ScenePngBuilder.Image( 100, 100, PngColor.Rgba, ( _, _ ) => new( 30, 90, 160 ) );
        var asset = new AssetId( new string( 'd', 64 ) );
        var picture = new ImageBackground( asset, ImageFit.Contain ) { Frame = new( 50, 0, 350, 300 ), Underlay = Blackboard };
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => png, colors: ( ) => InkColors.Print );
        using var pixels = ComposerTests.Target( );

        composer.Render( pixels, ComposerTests.Frame( [], background: picture ), new( new( 400, 300 ) ) );

        Assert.Equal( new SKColor( 255, 255, 255 ), pixels.GetPixel( 20, 150 ) );
        Assert.Equal( new SKColor( 30, 90, 160 ), pixels.GetPixel( 200, 150 ) );
    }

    [Fact]
    public void APngExportPaintsInTheProfileItIsGiven( )
    {
        var scene = Scene.Create( "Board", new BoardBackground( Blackboard ) ) with { Shapes = [ComposerTests.Box( 100, 100, Chalk )] };

        var png = DocumentRaster.Render( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new( new( 400, 300 ) ), 400, 300, _ => null,
            _ => null, ComposerTests.Font( ), stop: TestContext.Current.CancellationToken, colors: InkColors.Print );

        using var bitmap = SKBitmap.Decode( png );
        Assert.Equal( new SKColor( 255, 255, 255 ), bitmap.GetPixel( 300, 250 ) );
        Assert.True( Brightness( bitmap.GetPixel( 130, 120 ) ) < 30 );
    }

    /// <summary>A PDF page's own drawing operators carry the profile: paper and black ink in Print, the board and chalk as drawn otherwise.</summary>
    [Fact]
    public void APdfPagePaintsInTheProfileItIsGiven( )
    {
        var scene = Scene.Create( "Board", new BoardBackground( Blackboard ) ) with { Shapes = [ComposerTests.Box( 100, 100, Chalk )] };

        var page = new PdfPage( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new Viewport( new( 400, 300 ) ) );
        var print = PageContent( DocumentPdf.Render( [page], "Print", 1, _ => null, _ => null, DateTimeOffset.UnixEpoch,
            ComposerTests.Font( ), TestContext.Current.CancellationToken, InkColors.Print ) );

        var drawn = PageContent( DocumentPdf.Render( [page], "Drawn", 1, _ => null, _ => null, DateTimeOffset.UnixEpoch,
            ComposerTests.Font( ), TestContext.Current.CancellationToken ) );

        Assert.Contains( "1 1 1 rg", print, StringComparison.Ordinal );
        Assert.Contains( "0 0 0 rg", print, StringComparison.Ordinal );
        Assert.DoesNotContain( "0 0 0 rg", drawn, StringComparison.Ordinal );
    }

    private static SKBitmap Paint( InkColors colors, ImmutableArray<Shape> shapes, DisplayNode? chrome = null, byte[]? image = null )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, image is null ? null : _ => image, colors: ( ) => colors );
        var pixels = ComposerTests.Target( );
        composer.Render( pixels, ComposerTests.Frame( shapes, chrome, background: new BoardBackground( Blackboard ) ), new( new( 400, 300 ) ) );

        return pixels;
    }

    /// <summary>The first content stream of a PDF, inflated: the page's drawing operators.</summary>
    private static string PageContent( byte[] pdf )
    {
        var text = Encoding.Latin1.GetString( pdf );
        var start = text.IndexOf( "stream\n", StringComparison.Ordinal ) + "stream\n".Length;
        var end = text.IndexOf( "endstream", start, StringComparison.Ordinal );
        using var input = new MemoryStream( pdf[start..end] );
        using var inflated = new ZLibStream( input, CompressionMode.Decompress );
        using var reader = new StreamReader( inflated, Encoding.Latin1 );

        return reader.ReadToEnd( );
    }

    private static int Brightness( SKColor color ) => (color.Red + color.Green + color.Blue) / 3;

    private static int Blend( byte ink, byte board, float alpha ) => ( int ) MathF.Round( ink * alpha + board * (1 - alpha) );
}
