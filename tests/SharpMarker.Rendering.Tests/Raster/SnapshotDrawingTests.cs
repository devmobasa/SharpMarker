using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Pictures drawn on every frame are kept as immutable images, so a draw shares their pixels: a page transition's two snapshots and the
/// review's capture are not copied by Skia for each frame of the slide or each crop drag, nor wrapped in a new image each time.
/// </summary>
public sealed class SnapshotDrawingTests
{
    private const int WarmupPaints = 5;

    private const int MeasuredPaints = 30;

    /// <summary>Thirty repaints that draw kept images: none of the image wrappers a draw of a mutable bitmap makes, two for a transition.</summary>
    private const long RepaintBudgetBytes = 1024;

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RepaintingAPageTransitionDrawsItsSnapshotsWithoutCopyingThem( bool fade )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new PageTransitionPainter( text, _ => null );
        using var target = ComposerTests.Target( );
        using var canvas = new SKCanvas( target );
        var page = Session.Create( ).Document.Active with { Shapes = [ComposerTests.Box( 100, 100 )] };
        var backdrop = Backdrop.Of( BoardLook.Solid( new( 250, 250, 250 ) ), new InheritBackground( ) );
        var view = new Viewport( new( 400, 300 ) );
        var transition = new PageTransitionVisual( page, backdrop, view, page, backdrop, view, 0.4f, 1, fade );
        var bounds = new Rect2( 0, 0, 400, 300 );
        painter.Prepare( transition, 1, InkColors.AsDrawn, true );
        for ( var index = 0; index < WarmupPaints; index++ )
        {
            painter.Paint( canvas, bounds, transition );
        }

        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var index = 0; index < MeasuredPaints; index++ )
            {
                painter.Paint( canvas, bounds, transition );
            }
        } );

        Assert.True( bytes < RepaintBudgetBytes, $"{MeasuredPaints} transition repaints allocated {bytes} bytes." );
    }

    [Fact]
    public void RepaintingTheReviewDrawsItsCaptureWithoutCopyingIt( )
    {
        var png = ScenePngBuilder.Image( 300, 200, PngColor.Rgba, ( x, _ ) => x < 150 ? SKColors.Red : SKColors.Blue );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );
        using var target = ComposerTests.Target( );
        using var canvas = new SKCanvas( target );
        var review = new ReviewVisual( png, new( 50, 50, 350, 250 ), new( 60, 60, 340, 240 ), false );
        var node = new DisplayNode( new( NodeLayer.Overlay, "review", 0 ), new( 0, 0, 400, 300 ), NodeSpace.Screen, review );
        painter.RetainReview( png );
        for ( var index = 0; index < WarmupPaints; index++ )
        {
            painter.Paint( canvas, node );
        }

        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var index = 0; index < MeasuredPaints; index++ )
            {
                painter.Paint( canvas, node );
            }
        } );

        Assert.Equal( SKColors.Red, target.GetPixel( 100, 150 ) );
        Assert.True( bytes < RepaintBudgetBytes, $"{MeasuredPaints} review repaints allocated {bytes} bytes." );
    }
}
