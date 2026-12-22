using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Images;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed partial class TextHaloExportTests
{
    private static readonly CaptureGeometry Output = new( "TEST", 0, 0, Width, Height, Width, Height );

    /// <summary>
    /// A PDF page carries no desktop, but a live page's text has the halo the screen gives it over the frozen one; the page strokes white
    /// only for a white halo.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void APdfPageHasTheHaloTheScreenShows( bool live )
    {
        var (session, view) = live ? (LivePage( ), Frozen) : (BlackBoard( ), Live);

        using var screen = Screen( session, view );
        var made = PdfExportService.Prepare( session, [new( session.Document.ActiveScene, view )], "Halo", 1, Assets, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken, Shown.OverScreen( view ) );

        var pdf = Assert.IsType<byte[]>( made.Value );
        var page = PageContent( pdf );

        Assert.True( IsWhiteHalo( screen ), "The screen's halo is white" );
        Assert.Contains( "1 1 1 RG", page, StringComparison.Ordinal );
    }

    /// <summary>A region chosen over the frozen desktop the picker shows keeps the halo the picker showed.</summary>
    [Fact]
    public void ARegionCaptureWithDrawingsHasTheHaloThePickerShows( )
    {
        var session = LivePage( );

        using var screen = Screen( session, Frozen );
        var image = RegionReviewPreparation.Prepare( FakeDesktopCapture.Solid( Width, Height, 0, 0, 0 ), session, Frozen, new( 0, 0, Width, Height ),
            Assets, true, TestContext.Current.CancellationToken, colors: Shown.OverScreen( Frozen ) );

        using var drawings = SKBitmap.Decode( image.Region!.Drawings!.Png.ToArray( ) );

        Assert.True( IsWhiteHalo( screen ) );
        Assert.True( IsWhiteHalo( drawings ) );
    }

    /// <summary>
    /// A screenshot with drawings lays them over a fresh capture of the live desktop, where the screen knew nothing beneath them, so the
    /// text keeps its own colour's halo there; over a frozen desktop it has the halo the screen gives it there.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AScreenshotWithDrawingsHasTheHaloTheScreenShows( bool frozen )
    {
        var session = LivePage( );
        var view = frozen ? Frozen : Live;
        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( Width, Height, 0, 0, 0 ), true, null, Output: Output ) );
        var drawings = new AnnotatedDesktopCapture( session, view, Output, Assets, colors: Shown.OverScreen( view ) );

        using var screen = Screen( session, view );
        var result = await new CaptureService( direct: direct, drawings: drawings ).CaptureAsync( Output, "full", TestContext.Current.CancellationToken );

        using var shot = Bitmap( result.Pixels!.Value );

        Assert.Equal( frozen, IsWhiteHalo( screen ) );
        Assert.Equal( frozen, IsWhiteHalo( shot ) );
    }

    /// <summary>Print shows a black board as paper, so on screen and in every picture made in Print the text takes a black halo.</summary>
    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task APageShownInPrintHasTheSameHaloOnScreenInAnExportAndInACopy( )
    {
        var session = BlackBoard( );
        var scene = session.Document.Active;
        var print = InkColors.Print.WithTextHalo( TextHaloColor.Background );

        using var screen = Screen( session, Live, print );
        var result = await new ExportPreparationService( ).PrepareAsync( scene, session.Document.BackdropOf( scene ), Live, Native, session.Document.Assets,
            Assets, false, TestContext.Current.CancellationToken, colors: Exported( session, Live, print ) );

        var prepared = Assert.IsType<ReviewImage>( result.Value );
        using var export = SKBitmap.Decode( prepared.Png.ToArray( ) );
        using var copy = SKBitmap.Decode( SelectionImageExporter.Render( scene.Shapes, session.Document.Assets, Assets, 1, true,
            TestContext.Current.CancellationToken, Exported( session, Live, print ) ) );

        Assert.True( IsBlackHalo( screen ), "On paper the screen's halo is black" );
        Assert.True( IsBlackHalo( export ), "So is the export's" );
        Assert.True( IsBlackHalo( copy ), "And the copy's" );
    }

    /// <summary>
    /// A sanitized copy turns a live page into a transparent picture over a transparent underlay. Text added on it keeps the halo of the
    /// live desktop, which is what shows through, instead of reading the transparent pixels as black.
    /// </summary>
    [Fact]
    public void TextOnATransparentSanitizedPageHasTheHaloOfTheLiveDesktop( )
    {
        var copy = SanitizedCopyService.Prepare( Session.Create( ), new( Width, Height ), _ => null, TestContext.Current.CancellationToken );
        var active = copy.Session.Document.ActiveScene;
        var scenes = copy.Session.Document.Scenes.Select( scene => scene.Id == active ? scene with { Shapes = [Label( )] } : scene );
        var session = copy.Session with { Document = copy.Session.Document with { Scenes = [.. scenes] } };
        var page = session.Document.Active;

        ReadOnlyMemory<byte>? Read( AssetId id ) => copy.Assets.TryGetValue( id, out var bytes ) ? bytes : null;

        using var live = Screen( LivePage( ), Live );
        using var sanitized = SKBitmap.Decode( DocumentRaster.Render( page, session.Document.BackdropOf( page ), Live, Width, Height, Read,
            id => session.Document.Assets.GetValueOrDefault( id ), stop: TestContext.Current.CancellationToken, colors: Shown ) );

        Assert.IsType<ImageBackground>( page.Background );
        Assert.False( IsWhiteHalo( live ), "Over the live desktop the halo is the text's own black one" );
        Assert.False( IsWhiteHalo( sanitized ), "So it is over the transparent sanitized page" );
    }

    private static SKBitmap Bitmap( RasterPixels pixels )
    {
        var bitmap = new SKBitmap( pixels.Width, pixels.Height, SKColorType.Bgra8888, SKAlphaType.Premul );
        pixels.Bgra.Span.CopyTo( bitmap.GetPixelSpan( ) );

        return bitmap;
    }

    /// <summary>The first content stream of a PDF, inflated: the page's drawing operators.</summary>
    private static string PageContent( byte[] pdf )
    {
        var text = System.Text.Encoding.Latin1.GetString( pdf );
        var start = text.IndexOf( "stream\n", StringComparison.Ordinal ) + "stream\n".Length;
        var end = text.IndexOf( "endstream", start, StringComparison.Ordinal );
        using var input = new MemoryStream( pdf[start..end] );
        using var inflated = new System.IO.Compression.ZLibStream( input, System.IO.Compression.CompressionMode.Decompress );
        using var reader = new StreamReader( inflated, System.Text.Encoding.Latin1 );

        return reader.ReadToEnd( );
    }
}
