using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Rendering;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class ViewGestureTests
{
    [Theory]
    [InlineData( 5f / 3, false )]
    [InlineData( 2, false )]
    [InlineData( 5f / 3, true )]
    [InlineData( 2, true )]
    public void SharpSettleMatchesIndependentSerialStrokeTextAndImagePixels( float scale, bool textLabel )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var referenceText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var asset = new AssetId( new string( 'b', 64 ) );
        var png = ScenePngBuilder.Image( 32, 32, PngColor.Rgba, ( x, y ) => new( ( byte ) (x * 7), ( byte ) (y * 7), 90, 150 ) );
        var session = Session.Create( );
        var shapes = Enumerable
            .Range( 0, 2048 )
            .Select( index => ( Shape ) new StrokeShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( index % 48 * 20, index / 48 * 16 ), 0 ),
                Style = session.Tools.StyleFor( Tool.Pen ) with { Width = 9, Stroke = new( 180, 30, 90, 150 ) },
                Points = [new( 0, 0 ), new( 9, 12 ), new( 18, -4 )]
            } )
            .ToImmutableArray( )
            .Add( new ImageShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 300, 250 ), -0.1f ),
                Style = session.Tools.StyleFor( Tool.Image ),
                Asset = asset,
                Size = new( 100, 80 )
            } );

        if ( textLabel )
        {
            shapes = shapes.Add( new TextShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 80, 130 ), 0.2f ),
                Style = session.Tools.StyleFor( Tool.Text ),
                Text = "Sharp settle Ω",
                TextStyle = new( "Sans", 28 )
            } );
        }

        var nodes = ComposerTests.Frame( shapes );
        var visual = ( DocumentVisual ) nodes[1].Payload;
        using var composer = new FrameComposer( text, _ => png );
        using var actual = new SKBitmap( ( int ) MathF.Round( 900 * scale ), ( int ) MathF.Round( 700 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( actual.Info );
        var viewport = new Viewport( new( 900, 700 ) );
        composer.Render( actual, nodes, viewport, scale, refreshHz: 1_000_000 );
        viewport = viewport
            .ZoomAt( 1.2f, new( 400, 350 ) )
            .PanBy( new( -17.5f, 13.2f ) );

        composer.Render( actual, nodes, viewport, scale, transientView: true, refreshHz: 1_000_000 );
        var settled = composer.Render( actual, nodes, viewport, scale );
        Assert.True( settled.DocumentRepainted );
        using var painter = new ShapePainter( referenceText, _ => png );
        using var reference = SKSurface.Create( actual.Info );
        reference.Canvas.Clear( new SKColor( 250, 250, 250 ) );
        painter.PaintDocument( reference.Canvas, visual, viewport, scale: scale );
        Assert.True( reference.ReadPixels( expected.Info, expected.GetPixels( ), expected.RowBytes, 0, 0 ) );
        Assert.Equal( expected.Bytes, actual.Bytes );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void FrozenZoomUsesBandsWhenChangingStatusTouchesTheScreenEdge( bool changeStatus )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var id = new AssetId( new string( 'e', 64 ) );
        var bytes = ScenePngBuilder.Image( 32, 32, PngColor.Rgba, ( x, y ) => new( ( byte ) (x * 8), ( byte ) (y * 8), 90 ) );
        using var composer = new FrameComposer( text, _ => bytes );
        using var target = Target( 1, 1024, 1024 );
        var viewport = new Viewport( new( 1024, 1024 ) ) { Frozen = new( id, true ) };
        var status = new DisplayNode( new( NodeLayer.Chrome, TestNodeNames.Status, 0 ), new( 0, 1000, 1024, 1024 ), NodeSpace.Screen,
            new StatusVisual( "Zoom 1.0×", null ) );

        var nodes = ComposerTests.Frame( [], status, background: new TransparentBackground( ) );
        composer.Render( target, nodes, viewport, refreshHz: 1_000_000 );
        viewport = viewport.ZoomAt( 1.2f, new( 512, 512 ) );
        if ( changeStatus )
        {
            status = status with { Payload = new StatusVisual( "Zoom 1.2×", null ) };
        }

        var result = composer.Render( target, ComposerTests.Frame( [], status, background: new TransparentBackground( ) ), viewport, transientView: true,
            refreshHz: 1_000_000 );

        Assert.False( result.DocumentRepainted );
        Assert.True( composer.LastCompositeUsedBands );
        Assert.Equal( 1, result.ChromePaints );
    }

    [Fact]
    public void FrozenAssetReplacementInvalidatesTheRetainedViewDuringMotion( )
    {
        var first = new AssetId( new string( 'a', 64 ) );
        var second = new AssetId( new string( 'b', 64 ) );
        var blue = ScenePngBuilder.Image( 32, 32, PngColor.Rgb, ( _, _ ) => SKColors.Blue );
        var red = ScenePngBuilder.Image( 32, 32, PngColor.Rgb, ( _, _ ) => SKColors.Red );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new FrameComposer( text, id => id == first ? blue : red );
        using var pixels = ComposerTests.Target( );
        var viewport = new Viewport( new( 400, 300 ) ) { Zoom = 2, Frozen = new( first, true ) };
        var nodes = ComposerTests.Frame( [], background: new TransparentBackground( ) );
        painter.Render( pixels, nodes, viewport, 1 );
        Assert.Equal( SKColors.Blue, pixels.GetPixel( 200, 150 ) );
        viewport = viewport with { Frozen = new( second, true ) };
        painter.Render( pixels, nodes, viewport, 1, transientView: true );
        Assert.Equal( SKColors.Red, pixels.GetPixel( 200, 150 ) );
    }

    [Theory]
    [InlineData( 1, 400, 300 )]
    [InlineData( 1.25f, 400, 300 )]
    [InlineData( 2, 400, 300 )]
    [InlineData( 2, 2304, 1296 )]
    public void TransientViewSeparatesAdaptiveSharpFramesAndSettlesToIndependentSharpPixels( float scale, int width, int height )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var referenceText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var bytes = ScenePngBuilder.Image( 32, 32, PngColor.Rgba, ( x, y ) => new( ( byte ) (x * 8), ( byte ) (y * 8), 90 ) );
        using var composer = new FrameComposer( text, _ => bytes );
        using var full = new FrameComposer( referenceText, _ => bytes );
        using var actual = Target( scale, width, height );
        using var expected = Target( scale, width, height );
        var chrome = new DisplayNode( new( NodeLayer.Chrome, "sharp-toolbar", 0 ), new( 10, 10, 160, 40 ), NodeSpace.Screen,
            new WidgetVisual( "Button", "Sharp toolbar" ) );

        var nodes = ComposerTests.Frame( MixedDamageTests.MixedShapes( ), chrome );
        var viewport = new Viewport( new( width, height ) );
        composer.Render( actual, nodes, viewport, scale );
        for ( var index = 0; index < 12; index++ )
        {
            viewport = viewport
                .ZoomAt( 1.05f, new( width / 2, height / 2 ) )
                .PanBy( new( -3, -2 ) );

            var result = composer.Render( actual, nodes, viewport, scale, transientView: true );
            Assert.Equal( result.AdaptiveSharp, result.DocumentRepainted );
            Assert.Equal( 1, result.ChromePaints );
        }

        composer.Render( actual, nodes, viewport, scale );
        Assert.True( composer.IsSharp( viewport, nodes ) );
        full.Render( expected, nodes, viewport, scale, forceFull: true );
        Assert.Equal( expected.Bytes, actual.Bytes );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( 1.25f )]
    [InlineData( 2 )]
    public void WholePixelPanCopiesIntoAnotherSurfaceAndKeepsComplexScenesSharp( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var referenceText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var bytes = ScenePngBuilder.Image( 32, 32, PngColor.Rgba, ( x, y ) => new( ( byte ) (x * 8), ( byte ) (y * 8), 90 ) );
        using var composer = new FrameComposer( text, _ => bytes );
        using var full = new FrameComposer( referenceText, _ => bytes );
        using var actual = Target( scale );
        using var expected = Target( scale );
        var shapes = MixedDamageTests
            .MixedShapes( )
            .Where( shape => shape is not RedactionShape )
            .ToImmutableArray( );

        var nodes = ComposerTests.Frame( shapes );
        var viewport = new Viewport( new( 400, 300 ) ).ZoomAt( 2, new( 200, 150 ) );
        composer.Render( actual, nodes, viewport, scale );
        for ( var index = 0; index < 3; index++ )
        {
            viewport = viewport.PanBy( new( -8 / scale, -4 / scale ) );
            var result = composer.Render( actual, nodes, viewport, scale );
            Assert.True( result.DocumentRepainted );
            full.Render( expected, nodes, viewport, scale, forceFull: true );
            Assert.Equal( expected.Bytes, actual.Bytes );
        }
    }

    [Fact]
    public void WholePixelPanRepaintsOnlyStripsWhenNoShapeTouchesTheViewportEdges( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = Target( 1 );
        var nodes = ComposerTests.Frame( [ComposerTests.Box( 160, 130 )] );
        var viewport = new Viewport( new( 400, 300 ) ).ZoomAt( 2, new( 200, 150 ) );
        composer.Render( target, nodes, viewport );
        viewport = viewport.PanBy( new( -8, -4 ) );
        var result = composer.Render( target, nodes, viewport );
        Assert.Equal( 8 * 300 + 4 * 392, result.DocumentRegions.Sum( area => area.Width * area.Height ) );
    }

    [Fact]
    public void DocumentChangeOrForcedCapturePaintsSharpEvenDuringAGesture( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = Target( 1 );
        var box = ComposerTests.Box( 100, 100 );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( target, ComposerTests.Frame( [box] ), viewport );
        var movedView = viewport.ZoomAt( 1.5f, new( 200, 150 ) );
        Assert.True( composer.Render( target, ComposerTests.Frame( [box with { Size = new( 80, 60 ) }] ), movedView, transientView: true )
            .DocumentRepainted );

        Assert.True( composer.Render( target, ComposerTests.Frame( [box] ), movedView, forceFull: true, transientView: true )
            .DocumentRepainted );
    }

    [Fact]
    public void ViewMotionAllocationsDoNotGrowWithTenThousandShapes( )
    {
        static long Measure( int count )
        {
            using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
            using var composer = new FrameComposer( text );
            using var target = Target( 1 );
            var nodes = ComposerTests.Frame( Enumerable
                .Range( 0, count )
                .Select( index => ( Shape ) ComposerTests.Box( 100 + index % 100, 100 + index / 100 ) )
                .ToImmutableArray( ) );

            var viewport = new Viewport( new( 400, 300 ) );
            composer.Render( target, nodes, viewport );
            viewport = viewport.ZoomAt( 2, new( 200, 150 ) );
            composer.Render( target, nodes, viewport, transientView: true );
            Action drawFrames = ( ) =>
            {
                var sampleView = viewport;
                for ( var index = 0; index < 10; index++ )
                {
                    sampleView = sampleView.PanBy( new( -2, -1 ) );
                    composer.Render( target, nodes, sampleView, transientView: true );
                }
            };

            drawFrames( );

            return AllocationMeasurement.Minimum( drawFrames );
        }

        Assert.InRange( Measure( 10_000 ) - Measure( 10 ), long.MinValue, 64 * 1024 );
    }

    [Fact]
    public void HeldPanPaintsContentEnteringTheViewportBeforeRelease( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = Target( 1 );
        var nodes = ComposerTests.Frame( [ComposerTests.Box( 310, 130 )] );
        var viewport = new Viewport( new( 400, 300 ) ).ZoomAt( 2, new( 200, 150 ) );
        composer.Render( target, nodes, viewport );
        viewport = viewport.PanBy( new( -40, 0 ) );
        var result = composer.Render( target, nodes, viewport, transientView: true );
        Assert.Equal( new SKColor( 200, 20, 80 ), target.GetPixel( 390, 130 ) );
        Assert.False( result.DocumentRepainted );
    }

    [Fact]
    public void PanStartedBeforeZoomSettlesRefreshesTheNewlyExposedStrip( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = Target( 1 );
        var nodes = ComposerTests.Frame( [ComposerTests.Box( 310, 130 )] );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( target, nodes, viewport );
        viewport = viewport.ZoomAt( 2, new( 200, 150 ) );
        composer.Render( target, nodes, viewport, transientView: true );
        viewport = viewport.PanBy( new( -40, 0 ) );
        var result = composer.Render( target, nodes, viewport, transientView: true );
        Assert.False( result.ExposureRegions.IsEmpty );
        Assert.True( result.CachedViewResampled );
        Assert.Equal( new SKColor( 200, 20, 80 ), target.GetPixel( 390, 130 ) );
        Assert.False( result.DocumentRepainted );
        Assert.False( composer.IsSharp( viewport ) );
        composer.Render( target, nodes, viewport );
        Assert.True( composer.IsSharp( viewport ) );
    }

    [Fact]
    public void HeldPanAcrossAnEntireBufferStillShowsTheNewlyExposedContent( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = Target( 1 );
        var nodes = ComposerTests.Frame( [ComposerTests.Box( 340, 140 )] );
        var viewport = new Viewport( new( 400, 300 ) ).ZoomAt( 4, new( 200, 150 ) );
        composer.Render( target, nodes, viewport );
        viewport = viewport.PanBy( new( -500, 0 ) );
        var result = composer.Render( target, nodes, viewport, transientView: true );
        Assert.Equal( new SKColor( 200, 20, 80 ), target.GetPixel( 300, 150 ) );
        Assert.True( result.DocumentRepainted ); // A full exposure is honestly counted as a full repaint.
    }

    [Fact]
    public void ZoomMotionUsesNearestSamplingBetweenCachedPixels( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = Target( 1 );
        var nodes = ComposerTests.Frame( [
            ComposerTests.Box( 100, 100 ) with { Style = new( new Rgba( 0, 0, 0 ), 0, new Rgba( 0, 0, 0 ), 1, LineCap.Butt, LineJoin.Bevel ) }
        ] );

        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( target, nodes, viewport );
        var nearest = target.GetPixel( 99, 113 );
        composer.Render( target, nodes, viewport.ZoomAt( 1.5f, new( 0, 0 ) ), transientView: true );
        Assert.Equal( nearest, target.GetPixel( 149, 170 ) );
    }

    [Fact]
    public void TransientFramesRetireOversizedChromeTextAtEveryFrameBoundary( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), budget: 1 );
        using var composer = new FrameComposer( text );
        using var target = Target( 1 );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( target, ComposerTests.Frame( [] ), viewport );
        var chrome = new DisplayNode( new( NodeLayer.Chrome, "notice", 0 ), new( 20, 20, 300, 60 ), NodeSpace.Screen,
            new WidgetVisual( "Button", "A transient notice with oversized text" ) );

        composer.Render( target, ComposerTests.Frame( [], chrome ), viewport.ZoomAt( 2, new( 200, 150 ) ), transientView: true );
        Assert.Equal( 0, text.Usage.Bytes );
    }

    [Fact]
    public void RepeatedPanCyclesReuseTheirRetainedDocumentRaster( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = Target( 2 );
        var nodes = ComposerTests.Frame( [ComposerTests.Box( 160, 130 )] );
        var viewport = new Viewport( new( 400, 300 ) ).ZoomAt( 2, new( 200, 150 ) );
        composer.Render( target, nodes, viewport, 2 );
        for ( var index = 0; index < 10; index++ )
        {
            viewport = viewport.PanBy( new( (index & 1) == 0 ? -8 : 8, 0 ) );
            composer.Render( target, nodes, viewport, 2, transientView: true );
            composer.Render( target, nodes, viewport, 2 );
        }

        Assert.Equal( 1, composer.RasterAllocations );
        Assert.True( composer.IsSharp( viewport ) );
    }

    [Fact]
    public void SubPixelPanSnapsTheDocumentButSettlesAtTheExactRequestedPosition( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var referenceText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var full = new FrameComposer( referenceText );
        using var target = Target( 2 );
        using var expected = Target( 2 );
        var nodes = ComposerTests.Frame( [ComposerTests.Box( 160, 130 )] );
        var viewport = new Viewport( new( 400, 300 ) ).ZoomAt( 2, new( 200, 150 ) );
        composer.Render( target, nodes, viewport, 2 );
        viewport = viewport.PanBy( new( -0.15f, 0.15f ) );
        composer.Render( target, nodes, viewport, 2, transientView: true );
        full.Render( expected, nodes, viewport.PanBy( new( 0.15f, -0.15f ) ), 2 );
        Assert.Equal( expected.Bytes, target.Bytes );
        composer.Render( target, nodes, viewport, 2 );
        full.Render( expected, nodes, viewport, 2, forceFull: true );
        Assert.Equal( expected.Bytes, target.Bytes );
        Assert.True( composer.IsSharp( viewport ) );
    }

    [Fact]
    public void LongHeldPanRebasesAndKeepsExposureBoundedBeforeRelease( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var referenceText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var full = new FrameComposer( referenceText );
        using var target = Target( 1 );
        using var expected = Target( 1 );
        var nodes = ComposerTests.Frame( [ComposerTests.Box( 340, 140 )] );
        var viewport = new Viewport( new( 400, 300 ) ).ZoomAt( 4, new( 200, 150 ) );
        composer.Render( target, nodes, viewport );
        for ( var index = 0; index < 30; index++ )
        {
            viewport = viewport.PanBy( new( -20, 0 ) );
            var result = composer.Render( target, nodes, viewport, transientView: true );
            Assert.False( result.DocumentRepainted );
            Assert.InRange( result.ExposureRegions.Sum( box => box.Width * box.Height ), 0, 400 * 300 * 0.125f );
            full.Render( expected, nodes, viewport, forceFull: true );

            // Whole-pixel pans must preserve every pixel, including both sides of each cache rebase.
            Assert.Equal( expected.Bytes, target.Bytes );
        }

        composer.Render( target, nodes, viewport );
        Assert.Equal( expected.Bytes, target.Bytes );
        Assert.InRange( composer.RasterAllocations, 1, 2 );
    }

    private static SKBitmap Target( float scale, int width = 400, int height = 300 ) =>
        new( ( int ) (width * scale), ( int ) (height * scale), SKColorType.Bgra8888, SKAlphaType.Premul );
}
