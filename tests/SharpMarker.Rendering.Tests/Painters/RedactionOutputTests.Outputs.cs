using System.Collections.Immutable;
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

    private const string InkNode = "ink";

    private const string TransitionNode = "page-transition";

    private const string ThumbnailNode = "scene-list:thumbnail";

    private static readonly Point2 Centre = new( 200, 150 );

    private static readonly DateTimeOffset Now = new( 2026, 12, 1, 12, 0, 0, TimeSpan.Zero );

    /// <summary>The page over the frozen desktop at 100%.</summary>
    private static Viewport Desktop( ) => new( new( RedactedPage.Width, RedactedPage.Height ) ) { Frozen = new( RedactedPage.Picture, true ) };

    private static ImageBackground Background( ) => new( RedactedPage.Picture ) { Frame = new( 0, 0, RedactedPage.Width, RedactedPage.Height ) };

    private static FrameComposer Composer( SkiaTextLayoutEngine text, RedactedContent page ) => new( text, id => page.Asset( id ), colors: ( ) => page.Colors );

    private static byte[] Frame( RedactedContent page, Viewport viewport )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = Composer( text, page );
        using var target = ComposerTests.Target( );
        composer.Render( target, ComposerTests.Frame( page.Shapes, backdrop: Backdrop.Live ), viewport );

        return target.Bytes;
    }

    /// <summary>The page after everything on it was moved: nothing that was bare before the move, or beside a redaction then, may be left.</summary>
    private static byte[] FrameAfterMove( RedactedContent page )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = Composer( text, page );
        using var target = ComposerTests.Target( );
        composer.Render( target, ComposerTests.Frame( RedactedStacks.BeforeMove( page.Shapes ), backdrop: Backdrop.Live ), Desktop( ) );
        composer.Render( target, ComposerTests.Frame( page.Shapes, backdrop: Backdrop.Live ), Desktop( ) );

        return target.Bytes;
    }

    /// <summary>The page once its pictures came one after another, the last of them those of its shapes, which repaint only their own place.</summary>
    private static byte[] FrameAsPicturesArrive( RedactedContent page )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var target = ComposerTests.Target( );
        var arrived = new HashSet<AssetId>( );
        using var composer = new FrameComposer( text, colors: ( ) => page.Colors, backgroundPending: id => !arrived.Contains( id ),
            decodedAssets: id => arrived.Contains( id ) ? RasterDecoder.Decode( page.Asset( id ), CancellationToken.None ) : null );

        var frame = ComposerTests.Frame( page.Shapes, backdrop: Backdrop.Live );
        composer.Render( target, frame, Desktop( ) );
        foreach ( var picture in new[] { RedactedPage.Picture, RedactedPage.TilePicture } )
        {
            arrived.Add( picture );
            composer.InvalidateImages( picture );
            composer.Render( target, frame, Desktop( ) );
        }

        return target.Bytes;
    }

    /// <summary>
    /// A frame of dragging a box along the bottom of the page, beneath everything on it, so that every blur and pixelate it crosses works at a
    /// reduced scale. The box is the same in every version of the page.
    /// </summary>
    private static byte[] DragFrame( RedactedContent page )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = Composer( text, page );
        using var target = ComposerTests.Target( );
        var box = RedactedShapes.Box( new( 10, 60 ), new( 340, 160 ), RedactedShapes.Dark ) with { Id = new( new( 0, 1, 0, new byte[8] ) ) };
        box = box with { Style = box.Style with { Fill = null } };
        ImmutableArray<Shape> shapes = [box, .. page.Shapes];
        var drag = new MoveVisual( new HashSet<ShapeId> { box.Id }, new( 30, 20 ), null );
        composer.Render( target, ComposerTests.Frame( shapes, backdrop: Backdrop.Live ), Desktop( ) );
        composer.Render( target, ComposerTests.Frame( shapes, preview: drag, backdrop: Backdrop.Live ), Desktop( ) );

        return target.Bytes;
    }

    /// <summary>The page with a stroke being drawn across it, in two frames as it grows, whose halo looks at what is beneath it.</summary>
    private static byte[] InkFrame( RedactedContent page, bool pressure )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = Composer( text, page );
        using var target = ComposerTests.Target( );
        var stroke = RedactedShapes.PressureStroke( new( 10, 50 ), new( 390, 260 ), RedactedShapes.Dark );
        foreach ( var count in new[] { 2, stroke.Points.Length } )
        {
            var ink = new InkVisual( stroke with { Points = [], Pressure = null }, null, stroke.Points[..count] )
            {
                TailPressure = pressure ? stroke.Pressure!.Value[..count] : null
            };

            var live = new DisplayNode( new( NodeLayer.Live, InkNode, 0 ), new( 0, 0, RedactedPage.Width, RedactedPage.Height ), NodeSpace.World, ink );
            composer.Render( target, ComposerTests.Frame( page.Shapes, live, backdrop: Backdrop.Live ), Desktop( ) );
        }

        return target.Bytes;
    }

    /// <summary>A frame of a zoom-out gesture: the view at 200% made smaller while the gesture runs, before the frame that settles it.</summary>
    private static byte[] ZoomOutFrame( RedactedContent page, double refreshHz )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = Composer( text, page );
        using var target = ComposerTests.Target( );
        var frame = ComposerTests.Frame( page.Shapes, backdrop: Backdrop.Live );
        var zoomed = Desktop( ).ZoomAt( 2, Centre );

        composer.Render( target, frame, zoomed, refreshHz: refreshHz );
        composer.Render( target, frame, zoomed.ZoomAt( 0.625f, Centre ), transientView: true, refreshHz: refreshHz );

        return target.Bytes;
    }

    /// <summary>A pan at 200%: the kept pixels move, and the strips it exposes at the left and top cross the rectangle redaction.</summary>
    private static byte[] PanFrame( RedactedContent page )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = Composer( text, page );
        using var target = ComposerTests.Target( );
        var frame = ComposerTests.Frame( page.Shapes, backdrop: Backdrop.Live );
        var zoomed = Desktop( ).ZoomAt( 2, Centre );

        composer.Render( target, frame, zoomed, refreshHz: FastRefreshHz );
        var pan = composer.Render( target, frame, zoomed.PanBy( new( 30, 20 ) ), transientView: true, refreshHz: FastRefreshHz );

        // Only a frame that moves the kept pixels exposes strips; one painted whole would not test them.
        Assert.NotEmpty( pan.ExposureRegions );

        return target.Bytes;
    }

    /// <summary>How a page switch moves, and whether its pages are painted for it rather than taken from the pixels the composer keeps.</summary>
    private readonly record struct SwitchMotion( bool Fade = false, Rect2? Card = null, bool Repainted = false );

    /// <summary>Halfway from the page at 100% to a copy of it at 200%, so that both of the pages in the frame hold what may not show.</summary>
    private static byte[] SwitchFrame( RedactedContent page, SwitchMotion motion )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = Composer( text, page );
        using var target = ComposerTests.Target( );
        var left = Scene.Create( Title ) with { Shapes = page.Shapes };
        var opened = Scene.Create( Title ) with { Shapes = page.Shapes };
        var zoomed = Desktop( ).ZoomAt( 2, Centre );
        var visual = new PageTransitionVisual( left, Backdrop.Live, Desktop( ), opened, Backdrop.Live, zoomed, 0.5f, 1, motion.Fade ) { Card = motion.Card };
        var node = new DisplayNode( new( NodeLayer.Presentation, TransitionNode, 0 ), new( 0, 0, RedactedPage.Width, RedactedPage.Height ),
            NodeSpace.Screen, visual );

        // The composer uses the pixels it keeps only for a page it shows at the view the motion wants.
        var moved = new Vector2( motion.Repainted ? 12 : 0, 0 );
        composer.Render( target, ComposerTests.Frame( left.Shapes, backdrop: Backdrop.Live ), Desktop( ).PanBy( moved ) );
        composer.Render( target, ComposerTests.Frame( opened.Shapes, node, backdrop: Backdrop.Live ), zoomed.PanBy( moved ) );

        return target.Bytes;
    }

    /// <summary>The spotlight magnifying the rectangle's lower right corner, where the redaction meets the desktop.</summary>
    private static byte[] SpotlightFrame( RedactedContent page )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = Composer( text, page );
        using var target = ComposerTests.Target( );
        var spotlight = new DisplayNode( new( NodeLayer.Presentation, SpotlightNode, 0 ), new( 0, 0, RedactedPage.Width, RedactedPage.Height ),
            NodeSpace.Screen, new PresentationVisual( PresentationKind.Spotlight, new( 175, 130 ), 80, 160 / 255f ) { Magnification = 2 } );

        composer.Render( target, ComposerTests.Frame( page.Shapes, spotlight, backdrop: Backdrop.Live ), Desktop( ) );

        return target.Bytes;
    }

    /// <summary>
    /// A picture page and its thumbnail in the page list, at 45%. Much smaller, the pixel on a redaction's edge would be read from a coarser
    /// copy of the picture, whose pixels reach further into the redaction than the margin that the generated pages keep.
    /// </summary>
    private static byte[] ThumbnailFrame( RedactedContent page )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = Composer( text, page );
        using var target = ComposerTests.Target( );
        var scene = PicturePage( page ).Scene;
        var visual = new SceneThumbnailVisual( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new( RedactedPage.Width, RedactedPage.Height ) );
        var thumbnail = new DisplayNode( new( NodeLayer.Overlay, ThumbnailNode, 0 ), new( 100, 100, 280, 235 ), NodeSpace.Screen, visual );

        composer.Render( target, ComposerTests.Frame( scene.Shapes, thumbnail, background: scene.Background ), Desktop( ) );

        return target.Bytes;
    }

    /// <summary>A PNG of the page over the frozen desktop, as an export or a screenshot renders it.</summary>
    private static byte[] PngExport( RedactedContent page )
    {
        var scene = Scene.Create( Title ) with { Shapes = page.Shapes };

        return DocumentRaster.Render( scene, Backdrop.Live, Desktop( ), RedactedPage.Width, RedactedPage.Height, id => page.Asset( id ), page.Info,
            ComposerTests.Font( ), stop: TestContext.Current.CancellationToken, colors: page.Colors.OverScreen( Desktop( ) ) );
    }

    private static byte[] PdfExport( RedactedContent page ) => DocumentPdf.Render( [PicturePage( page )], Title, 1, id => page.Asset( id ),
        page.Info, Now, ComposerTests.Font( ), TestContext.Current.CancellationToken, page.Colors );

    private static byte[] SvgExport( RedactedContent page ) => DocumentSvg.Render( [PicturePage( page )], 1, id => page.Asset( id ),
        page.Info, ComposerTests.Font( ), TestContext.Current.CancellationToken, page.Colors )[0];

    /// <summary>A page whose picture lies beneath its redactions, as files are made from pages.</summary>
    private static PdfPage PicturePage( RedactedContent page )
    {
        var scene = Scene.Create( Title ) with { Background = Background( ), Shapes = page.Shapes };

        return new( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new( new( RedactedPage.Width, RedactedPage.Height ) ) );
    }
}
