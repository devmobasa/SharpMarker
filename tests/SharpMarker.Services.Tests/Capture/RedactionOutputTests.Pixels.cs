using System.Security.Cryptography;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Rendering;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>
/// A screenshot with drawings hands the desktop to the renderer as pixels and takes pixels back. It is the same picture, byte for byte, as one
/// whose desktop is compressed to a PNG before the page is drawn and whose picture is compressed and read again after it.
/// </summary>
public sealed partial class RedactionOutputTests
{
    private const byte Opaque = 255;

    private const byte Translucent = 128;

    /// <summary>The pixel size of the desktop beneath the page: at its own size, at a scale of 1.5, and at a scale that rounds the width up.</summary>
    private static readonly (int Width, int Height)[] DesktopSizes = [(400, 300), (600, 450), (501, 375)];

    public static TheoryData<RedactionMode, RedactedMarks, byte?> ScreenshotPages( )
    {
        var pages = new TheoryData<RedactionMode, RedactedMarks, byte?>( );
        foreach ( var mode in Enum.GetValues<RedactionMode>( ) )
        {
            foreach ( var marks in Enum.GetValues<RedactedMarks>( ) )
            {
                pages.Add( mode, marks, null );
                pages.Add( mode, marks, Opaque );
                pages.Add( mode, marks, Translucent );
            }
        }

        return pages;
    }

    /// <param name="board">The alpha of a white board that covers the desktop; null for the desktop itself.</param>
    [Theory]
    [MemberData( nameof( ScreenshotPages ) )]
    public void AScreenshotMadeFromPixelsIsTheOneMadeThroughPngs( RedactionMode mode, RedactedMarks marks, byte? board ) =>
        AssertSameScreenshots( RedactedPage.Content( mode, marks, Beneath.Original ), board );

    [Fact]
    public void AScreenshotOfARandomPageMadeFromPixelsIsTheOneMadeThroughPngs( ) =>
        RedactedStacks.Pages.Sample( pieces => AssertSameScreenshots( RedactedStacks.Content( pieces, changed: false ), board: null ), iter: GeneratedPages,
            threads: 1 );

    /// <summary>An export that captures the live desktop draws it from its pixels too, both for a direct export and for the review card.</summary>
    [Theory]
    [InlineData( RedactionMode.Secure, false )]
    [InlineData( RedactionMode.BlackOut, true )]
    [InlineData( RedactionMode.Blur, true )]
    public async Task AnExportOverTheLiveDesktopIsTheOneMadeThroughAPng( RedactionMode mode, bool preview )
    {
        var page = RedactedPage.Content( mode, RedactedMarks.Above, Beneath.Original );
        var scene = Page( page ).Document.Active;
        var view = Desktop( ) with { Frozen = null };
        foreach ( var (width, height) in DesktopSizes )
        {
            var desktop = Pixels( ScenePngBuilder.Image( width, height, PngColor.Rgb, ScenePixels.Pattern ) );
            var service = new ExportPreparationService( new FakeDesktopCapture( new( desktop, true, null ) ) );
            var plan = new ExportPlan( width, height, 1, null, null );

            var prepared = await service.PrepareAsync( scene, Backdrop.Live, view, plan, Metadata( page ), Assets( page ), true,
                TestContext.Current.CancellationToken, colors: page.Colors, preview: preview );

            var image = Assert.IsType<ReviewImage>( prepared.Value );
            Assert.Equal( ExportedThroughAPng( desktop, scene, view, page ), image.Png.ToArray( ) );
        }
    }

    private static byte[] ExportedThroughAPng( RasterPixels desktop, Scene scene, Viewport view, RedactedContent page )
    {
        var png = CapturePixels.Png( desktop )!;
        var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( png ) ) );
        var backdrop = new Backdrop( null, new ImageBackground( id, ImageFit.Stretch ) { Frame = view.DesktopArea } );

        return DocumentRaster.Render( scene, backdrop, view, desktop.Width, desktop.Height, asset => asset == id ? png : page.Asset( asset ), page.Info,
            stop: TestContext.Current.CancellationToken, colors: page.Colors );
    }

    private static void AssertSameScreenshots( RedactedContent page, byte? board )
    {
        var session = board is { } alpha ? OnBoard( Page( page ), alpha ) : Page( page );
        foreach ( var (width, height) in DesktopSizes )
        {
            var desktop = Pixels( ScenePngBuilder.Image( width, height, PngColor.Rgb, ScenePixels.Pattern ) );
            foreach ( var view in new[] { Desktop( ) with { Frozen = null }, Desktop( ), Desktop( ).ZoomAt( 2, Centre ) } )
            {
                var composed = AnnotatedDesktopCapture.Compose( new( desktop, true, null ), desktop, session, session.Document.Active, view, Assets( page ),
                    true, page.Colors.OverScreen( view ), TestContext.Current.CancellationToken );

                var expected = ThroughPngs( desktop, session, view, page );
                var actual = Assert.NotNull( composed.Pixels );

                Assert.Equal( (width, height), (actual.Width, actual.Height) );
                Assert.True( expected.Bgra.Span.SequenceEqual( actual.Bgra.Span ), $"The screenshot differs at {width} x {height}, zoom {view.Zoom}." );
            }
        }
    }

    /// <summary>The same picture with every step handing on a PNG: the desktop, the drawn page, and the page laid over the desktop.</summary>
    private static RasterPixels ThroughPngs( RasterPixels desktop, Session session, Viewport view, RedactedContent page )
    {
        var scene = session.Document.Active;
        var backdrop = session.Document.BackdropOf( scene );
        var png = CapturePixels.Png( desktop )!;
        var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( png ) ) );
        var shown = view.Frozen is null ? view with { Frozen = new( id, true ) } : view;

        ReadOnlyMemory<byte>? Read( AssetId asset ) => asset == id ? png : page.Asset( asset );

        var rendered = DocumentRaster.Render( scene, backdrop, shown, desktop.Width, desktop.Height, Read,
            asset => session.Document.Assets.GetValueOrDefault( asset ), stop: TestContext.Current.CancellationToken,
            colors: page.Colors.OverScreen( view ) );

        if ( !backdrop.IsLive )
        {
            rendered = ExportPixels.OverDesktop( desktop, rendered );
        }

        return Pixels( rendered );
    }

    /// <summary>The session with a white board of this alpha beneath its active page.</summary>
    private static Session OnBoard( Session session, byte alpha )
    {
        var active = session.Document.Active.Board;
        var look = BoardLook.Solid( new( 255, 255, 255, alpha ) );
        var boards = session.Document.Boards.Select( board => board.Id == active ? board with { Look = look } : board );

        return session with { Document = session.Document with { Boards = [.. boards] } };
    }
}
