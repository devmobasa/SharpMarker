using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>Each output of the redacted page, made over one version of what lies beneath it.</summary>
public sealed partial class RedactionOutputTests
{
    /// <summary>The refresh rate the composer assumes for a display.</summary>
    private const double DisplayRefreshHz = 60;

    /// <summary>A refresh rate high enough that the composer keeps every gesture frame sharp.</summary>
    private const double FastRefreshHz = 1_000_000;

    private const string Title = "Redacted";

    private const string SpotlightNode = "spotlight";

    private const string ThumbnailNode = "scene-list:thumbnail";

    private static readonly AssetId Picture = new( new string( 'b', 64 ) );

    private static readonly Point2 Centre = new( 200, 150 );

    private static readonly DateTimeOffset Now = new( 2026, 12, 1, 12, 0, 0, TimeSpan.Zero );

    /// <summary>The page over the frozen desktop at 100%.</summary>
    private static Viewport Desktop( ) => new( new( RedactedPage.Width, RedactedPage.Height ) ) { Frozen = new( Picture, true ) };

    private static ImageBackground Background( ) => new( Picture ) { Frame = new( 0, 0, RedactedPage.Width, RedactedPage.Height ) };

    private static byte[] Frame( RedactionMode mode, byte[] png, Viewport viewport )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => png );
        using var target = ComposerTests.Target( );
        composer.Render( target, ComposerTests.Frame( RedactedPage.Redactions( mode ), backdrop: Backdrop.Live ), viewport );

        return target.Bytes;
    }

    /// <summary>A frame of a zoom-out gesture: the view at 200% made smaller while the gesture runs, before the frame that settles it.</summary>
    private static byte[] ZoomOutFrame( RedactionMode mode, byte[] png, double refreshHz )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => png );
        using var target = ComposerTests.Target( );
        var frame = ComposerTests.Frame( RedactedPage.Redactions( mode ), backdrop: Backdrop.Live );
        var zoomed = Desktop( ).ZoomAt( 2, Centre );

        composer.Render( target, frame, zoomed, refreshHz: refreshHz );
        composer.Render( target, frame, zoomed.ZoomAt( 0.625f, Centre ), transientView: true, refreshHz: refreshHz );

        return target.Bytes;
    }

    /// <summary>A pan at 200%: the kept pixels move, and the strips it exposes at the left and top cross the rectangle redaction.</summary>
    private static byte[] PanFrame( RedactionMode mode, byte[] png )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => png );
        using var target = ComposerTests.Target( );
        var frame = ComposerTests.Frame( RedactedPage.Redactions( mode ), backdrop: Backdrop.Live );
        var zoomed = Desktop( ).ZoomAt( 2, Centre );

        composer.Render( target, frame, zoomed, refreshHz: FastRefreshHz );
        var pan = composer.Render( target, frame, zoomed.PanBy( new( 30, 20 ) ), transientView: true, refreshHz: FastRefreshHz );

        // Only a frame that moves the kept pixels exposes strips; one painted whole would not test them.
        Assert.NotEmpty( pan.ExposureRegions );

        return target.Bytes;
    }

    /// <summary>The spotlight magnifying the rectangle's lower right corner, where the redaction meets the desktop.</summary>
    private static byte[] SpotlightFrame( RedactionMode mode, byte[] png )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => png );
        using var target = ComposerTests.Target( );
        var spotlight = new DisplayNode( new( NodeLayer.Presentation, SpotlightNode, 0 ), new( 0, 0, RedactedPage.Width, RedactedPage.Height ),
            NodeSpace.Screen, new PresentationVisual( PresentationKind.Spotlight, new( 175, 130 ), 80, 160 / 255f ) { Magnification = 2 } );

        composer.Render( target, ComposerTests.Frame( RedactedPage.Redactions( mode ), spotlight, backdrop: Backdrop.Live ), Desktop( ) );

        return target.Bytes;
    }

    /// <summary>A picture page and its thumbnail in the page list.</summary>
    private static byte[] ThumbnailFrame( RedactionMode mode, byte[] png )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => png );
        using var target = ComposerTests.Target( );
        var scene = PicturePage( mode ).Scene;
        var visual = new SceneThumbnailVisual( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new( RedactedPage.Width, RedactedPage.Height ) );
        var thumbnail = new DisplayNode( new( NodeLayer.Overlay, ThumbnailNode, 0 ), new( 100, 100, 180, 160 ), NodeSpace.Screen, visual );

        composer.Render( target, ComposerTests.Frame( scene.Shapes, thumbnail, background: scene.Background ), Desktop( ) );

        return target.Bytes;
    }

    /// <summary>A PNG of the page over the frozen desktop, as an export or a screenshot renders it.</summary>
    private static byte[] PngExport( RedactionMode mode, byte[] png )
    {
        var scene = Scene.Create( Title ) with { Shapes = RedactedPage.Redactions( mode ) };

        return DocumentRaster.Render( scene, Backdrop.Live, Desktop( ), RedactedPage.Width, RedactedPage.Height, _ => png, _ => null,
            ComposerTests.Font( ), stop: TestContext.Current.CancellationToken );
    }

    private static byte[] PdfExport( RedactionMode mode, byte[] png ) => DocumentPdf.Render( [PicturePage( mode )], Title, 1, _ => png,
        _ => PictureInfo( png ), Now, ComposerTests.Font( ), TestContext.Current.CancellationToken );

    private static byte[] SvgExport( RedactionMode mode, byte[] png ) => DocumentSvg.Render( [PicturePage( mode )], 1, _ => png,
        _ => PictureInfo( png ), ComposerTests.Font( ), TestContext.Current.CancellationToken )[0];

    /// <summary>A page whose picture lies beneath its redactions, as files are made from pages.</summary>
    private static PdfPage PicturePage( RedactionMode mode )
    {
        var scene = Scene.Create( Title ) with { Background = Background( ), Shapes = RedactedPage.Redactions( mode ) };

        return new( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new( new( RedactedPage.Width, RedactedPage.Height ) ) );
    }

    private static AssetInfo PictureInfo( byte[] png ) => new( Picture, "image/png", RedactedPage.Width, RedactedPage.Height, png.Length );
}
