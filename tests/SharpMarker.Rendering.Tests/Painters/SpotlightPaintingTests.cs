using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class SpotlightPaintingTests
{
    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void BoardAndDrawingsHaveStableOneAndTwoTimesPixels( int magnification )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var shapes = ImmutableArray.Create<Shape>( ComposerTests.Box( 210, 125 ), ComposerTests.Box( 135, 175, new( 30, 100, 200 ) ) );
        var frame = Frame( shapes, 200, magnification );
        composer.Render( target, frame, new( new( 400, 300 ) ) );

        // The red box starts ten pixels right of the pointer; at 2× its left edge is twenty pixels away.
        Assert.Equal( magnification == 1 ? new SKColor( 200, 20, 80 ) : new SKColor( 250, 250, 250 ), target.GetPixel( 211, 150 ) );
        Assert.Equal( new SKColor( 200, 20, 80 ), target.GetPixel( 230, 150 ) );
        Assert.Equal( new SKColor( 250, 250, 250 ), target.GetPixel( 200, 150 ) );
        GoldenTests.Compare( "spotlight-board-" + magnification + ".png", target );
    }

    [Theory]
    [InlineData( 1, 0 )]
    [InlineData( 2, 0 )]
    [InlineData( 1.6666666f, 0.35f )]
    public void MotionAndSourceEditsMatchFreshFullFrames( float scale, float feather )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var otherText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var reference = new FrameComposer( otherText );
        using var target = new SKBitmap( ( int ) MathF.Round( 400 * scale ), ( int ) MathF.Round( 300 * scale ), SKColorType.Rgba8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( target.Info );
        var viewport = new Viewport( new( 400, 300 ) );
        var shape = ComposerTests.Box( 210, 125 );
        for ( var index = 0; index < 8; index++ )
        {
            var color = index < 4 ? new Rgba( 200, 20, 80 ) : new( 20, 150, 70 );
            var changed = shape with { Style = shape.Style with { Fill = color, Stroke = color } };
            var frame = Frame( [changed], 190 + index % 4 * 7.3f, 2, feather );
            var result = composer.Render( target, frame, viewport, scale );
            reference.Render( expected, frame, viewport, scale, forceFull: true );
            Assert.Equal( expected.Bytes, target.Bytes );
            if ( index > 0 )
            {
                Assert.True( result.Regions.Sum( box => box.Width * box.Height ) < target.Width * target.Height );
            }
        }
    }

    /// <summary>
    /// Another monitor draws the toolbar monitor's spotlight moved by its place, 1000 to the right here: as the opening moves, only its old and
    /// new places on this monitor repaint, and every frame matches a full repaint.
    /// </summary>
    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void ASpotlightMovedOntoAnotherMonitorRepaintsWhereItsOpeningIs( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var otherText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var reference = new FrameComposer( otherText );
        using var target = new SKBitmap( ( int ) MathF.Round( 400 * scale ), ( int ) MathF.Round( 300 * scale ), SKColorType.Rgba8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( target.Info );
        var viewport = new Viewport( new( 400, 300 ) );
        for ( var index = 0; index < 6; index++ )
        {
            var spotlight = new PresentationVisual( PresentationKind.Spotlight, new( 1150 + index * 23, 150 ), 80, 160 / 255f );
            var node = new DisplayNode( new( NodeLayer.Presentation, "spotlight", 0 ), new( 1000, 0, 1400, 300 ), NodeSpace.Screen, spotlight )
            {
                Offset = new( -1000, 0 )
            };

            var frame = ComposerTests.Frame( [ComposerTests.Box( 210, 125 )] ).Add( node );
            composer.Render( target, frame, viewport, scale );
            reference.Render( expected, frame, viewport, scale, forceFull: true );
            Assert.Equal( expected.Bytes, target.Bytes );
        }
    }

    [Fact]
    public void TransparentDesktopKeepsTheUnmagnifiedDrawings( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var frame = Frame( [ComposerTests.Box( 210, 125 )], 200, 2, backdrop: Backdrop.Live );
        composer.Render( target, frame, new( new( 400, 300 ) ) );

        Assert.Equal( new SKColor( 200, 20, 80 ), target.GetPixel( 211, 150 ) );
        Assert.Equal( 0, target.GetPixel( 200, 150 ).Alpha );
    }

    [Theory]
    [InlineData( 0 )]
    [InlineData( 0.5f )]
    public void EnlargedPixelsAreClippedAndFeatherReturnsToTheOriginal( float feather )
    {
        using var pixels = new SKBitmap( 400, 300, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( pixels );
        canvas.Clear( SKColors.White );
        using var sourceBitmap = new SKBitmap( pixels.Info );
        sourceBitmap.Erase( SKColors.Red );
        using var source = SKImage.FromBitmap( sourceBitmap );
        using var magnifier = new SpotlightMagnifier( );
        var visual = new PresentationVisual( PresentationKind.Spotlight, new( 200, 150 ), 80, 0.6f ) { Magnification = 2, Feather = feather };
        magnifier.Paint( canvas, source, visual, 1, SKMatrix.Identity );

        Assert.Equal( SKColors.Red, pixels.GetPixel( 200, 150 ) );
        Assert.Equal( SKColors.White, pixels.GetPixel( 285, 150 ) );
        Assert.Equal( 255, pixels.GetPixel( 275, 150 ).Alpha );
        if ( feather == 0 )
        {
            Assert.Equal( SKColors.Red, pixels.GetPixel( 275, 150 ) );
        }
        else
        {
            Assert.True( pixels.GetPixel( 275, 150 ).Green > 180 );
        }
    }

    [Theory]
    [InlineData( 80 )]
    [InlineData( 1023 )]
    public void RepaintingTheMagnifierAllocatesNoManagedObjectsAfterWarmup( float radius )
    {
        using var target = ComposerTests.Target( );
        using var canvas = new SKCanvas( target );
        using var source = SKImage.FromBitmap( target );
        using var magnifier = new SpotlightMagnifier( );
        var visual = new PresentationVisual( PresentationKind.Spotlight, new( 200, 150 ), radius, 0.6f ) { Magnification = 2, Feather = 0.35f };
        for ( var index = 0; index < 10; index++ )
        {
            magnifier.Paint( canvas, source, visual, 1, SKMatrix.Identity );
        }

        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var index = 0; index < 30; index++ )
            {
                magnifier.Paint( canvas, source, visual, 1, SKMatrix.Identity );
            }
        } );

        Assert.Equal( 0, bytes );
    }

    internal static ImmutableArray<DisplayNode> Frame( ImmutableArray<Shape> shapes, float x, float magnification, float feather = 0,
        Backdrop? backdrop = null ) => ComposerTests.Frame( shapes, backdrop: backdrop ).Add( new( new( NodeLayer.Presentation, "spotlight", 0 ),
        new( 0, 0, 400, 300 ), NodeSpace.Screen, new PresentationVisual( PresentationKind.Spotlight, new( x, 150 ), 80, 160 / 255f )
        {
            Magnification = magnification,
            Feather = feather
        } ) );
}
