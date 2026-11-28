using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed class ShapePenPaintingTests
{
    [Theory]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    public void RecycledShapePenPixelsMatchAFreshRasterAcrossDisjointStrokes( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var actual = new SKBitmap( ( int ) MathF.Round( 800 * scale ), ( int ) MathF.Round( 600 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( actual.Info );
        var s = Scenario
            .Start( )
            .Command( CommandNames.SetDrawingThickness, 20f )
            .Key( TestKeys.S );

        foreach ( var origin in new Point2[] { new( 80, 250 ), new( 500, 420 ), new( 240, 300 ) } )
        {
            s.Press( origin.X, origin.Y );
            for ( var point = 1; point <= 40; point++ )
            {
                s.Move( origin.X + point * 2, origin.Y + 25 * MathF.Sin( point / 3f ) );
                var frame = s.App.Build( );
                composer.Render( actual, frame, s.App.State.Viewport, scale );
                using var fresh = new FrameComposer( text );
                fresh.Render( expected, frame, s.App.State.Viewport, scale, forceFull: true );
                Assert.True( actual
                    .Bytes.AsSpan( )
                    .SequenceEqual( expected.Bytes ), "Reusing a live raster must remove the previous stroke and preserve every pixel of the new stroke." );
            }

            s
                .Key( TestKeys.Escape )
                .Release( );

            composer.Render( actual, s.App.Build( ), s.App.State.Viewport, scale );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AnOutputSizeOrScaleChangeRetiresTheSpareRecognitionRaster( bool scaleChange )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var s = Scenario
            .Start( size: new( 800, 600 ) )
            .Key( TestKeys.S );

        using var first = new SKBitmap( 1600, 1200, SKColorType.Bgra8888, SKAlphaType.Premul );
        s
            .Press( 200, 200 )
            .Move( 200.8f, 201 );

        composer.Render( first, s.App.Build( ), s.App.State.Viewport, 2 );
        s
            .Key( TestKeys.Escape )
            .Release( );

        composer.Render( first, s.App.Build( ), s.App.State.Viewport, 2 );
        var previousBytes = composer.LiveRasterAllocatedBytes;
        var scale = scaleChange ? 1 : 2;
        if ( !scaleChange )
        {
            s.App.ResizeViewport( new( 400, 300 ) );
        }

        using var next = new SKBitmap( 800, 600, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( next, s.App.Build( ), s.App.State.Viewport, scale );
        s
            .Press( 200, 200 )
            .Move( 200.8f, 201 );

        composer.Render( next, s.App.Build( ), s.App.State.Viewport, scale );
        Assert.True( composer.LiveRasterAllocatedBytes > previousBytes,
            "A display change must retire the old native spare instead of retaining the larger raster" );
    }

    [Fact]
    public void RotatedMiterRectanglePaintedBoundsIncludeItsOuterCorners( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new SharpMarker.Rendering.Painters.ShapePainter( text );
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 200, 200 ), MathF.PI / 4 ),
            Size = new( 100, 100 ),
            Style = ToolSettings
                    .Create( )
                    .StyleFor( Tool.Rectangle ) with
            {
                Width = 20,
                Join = LineJoin.Miter,
                Cap = LineCap.Round
            }
        };

        var bounds = painter.PaintedBounds( shape );
        var corner = shape
            .Placement.Transform( new( 0, 0, 100, 100 ) )
            .Transform( new Point2( -10, -10 ) );

        Assert.True( bounds.Contains( corner ), "A rotated miter corner must fit inside the damaged paint bounds." );
    }

    [Fact]
    public void UndoOfShapeRecognitionRestoresExactlyTheInkThatWasDrawn( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new FrameComposer( text );
        using var actual = new SKBitmap( 800, 600, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( actual.Info );
        var s = Scenario
            .Start( size: new( 800, 600 ) )
            .Key( TestKeys.S )
            .Press( 460, 300 );

        for ( var index = 1; index <= 96; index++ )
        {
            var angle = Math.Tau * index / 96;
            s.Move( ( float ) (400 + 60 * Math.Cos( angle )), ( float ) (300 + 60 * Math.Sin( angle )) );
        }

        var normal = Scenario
            .Start( size: new( 800, 600 ) )
            .Press( 460, 300 );

        for ( var index = 1; index <= 96; index++ )
        {
            var angle = Math.Tau * index / 96;
            normal.Move( ( float ) (400 + 60 * Math.Cos( angle )), ( float ) (300 + 60 * Math.Sin( angle )) );
        }

        normal.Release( );
        var source = Assert.IsType<StrokeShape>( Assert.Single( normal.Scene.Shapes ) );
        s
            .Release( )
            .Command( CommandNames.Undo );

        var kept = Assert.IsType<StrokeShape>( Assert.Single( s.Scene.Shapes ) );
        painter.Render( actual, ComposerTests.Frame( [kept] ), s.App.State.Viewport );
        using var reference = new FrameComposer( text );
        reference.Render( expected, ComposerTests.Frame( [source] ), s.App.State.Viewport );
        Assert.True( actual
            .Bytes.AsSpan( )
            .SequenceEqual( expected.Bytes ), "Recognise undo must restore exactly the smoothed ink the normal pen commits." );
    }

    [Theory]
    [InlineData( 1f )]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    public void TwentyPixelRecognizedLinePreviewPaintsExactlyTheCommittedStrokeAndCaps( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var committedText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var previewComposer = new FrameComposer( text );
        using var committedComposer = new FrameComposer( committedText );
        using var actual = new SKBitmap( ( int ) MathF.Round( 800 * scale ), ( int ) MathF.Round( 600 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( actual.Info );
        var s = Scenario
            .Start( )
            .Command( CommandNames.SetDrawingThickness, 20f )
            .Key( TestKeys.S )
            .Press( 200, 300 )
            .Move( 400, 300 );

        var node = Assert.Single( s
            .App.Build( )
            .Where( item => item.Payload is RecognizedShapeVisual ) );

        var recognized = Assert.IsType<RecognizedShapeVisual>( node.Payload ).Shape;

        var background = new TransparentBackground( );
        previewComposer.Render( actual, ComposerTests
            .Frame( [], background: background )
            .Add( node ), s.App.State.Viewport, scale );

        s.Release( );
        Assert.Equal( recognized, Assert.Single( s.Scene.Shapes ) );
        committedComposer.Render( expected, ComposerTests.Frame( s.Scene.Shapes, background: background ), s.App.State.Viewport, scale );
        var actualBytes = actual.Bytes;
        var expectedBytes = expected.Bytes;
        var difference = Enumerable
            .Range( 0, actualBytes.Length )
            .FirstOrDefault( index => actualBytes[index] != expectedBytes[index], -1 );

        Assert.True( difference < 0,
            $"Preview differs at ({difference / 4 % actual.Width},{difference / 4 / actual.Width}): " +
            (difference < 0 ? "none" : $"{actualBytes[difference]} vs {expectedBytes[difference]}") );

        Assert.True( actual.GetPixel( ( int ) (300 * scale), ( int ) (292 * scale) )
                         .Alpha >
                     0 );
    }

    [Theory]
    [InlineData( 800, 600, 1f )]
    [InlineData( 800, 600, 2f )]
    [InlineData( 2304, 1296, 5f / 3f )]
    public void LiveRecognitionAndItsFadingChipMatchFullPaintingWithChangingChrome( int width, int height, float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var otherText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var partial = new FrameComposer( text );
        using var full = new FrameComposer( otherText );
        using var actual = new SKBitmap( ( int ) MathF.Round( width * scale ), ( int ) MathF.Round( height * scale ), SKColorType.Bgra8888,
            SKAlphaType.Premul );

        using var expected = new SKBitmap( actual.Info );
        var s = Scenario
            .Start( size: new( width, height ) )
            .Key( TestKeys.S )
            .Press( 460, 300 );

        var sequence = 0;

        void Compare( )
        {
            var frame = s.App.Build( );
            partial.Render( actual, frame, s.App.State.Viewport, scale );
            full.Render( expected, frame, s.App.State.Viewport, scale, forceFull: true );
            sequence++;
            var same = actual
                .Bytes.AsSpan( )
                .SequenceEqual( expected.Bytes );

            if ( !same )
            {
                var folder = Path.Combine( AppContext.BaseDirectory, "render-failures", "shape-pen-" + width + "-" + scale + "-" + sequence );
                Directory.CreateDirectory( folder );
                using var actualImage = SKImage.FromBitmap( actual );
                using var expectedImage = SKImage.FromBitmap( expected );
                File.WriteAllBytes( Path.Combine( folder, "actual.png" ), actualImage
                    .Encode( )
                    .ToArray( ) );

                File.WriteAllBytes( Path.Combine( folder, "expected.png" ), expectedImage
                    .Encode( )
                    .ToArray( ) );
            }

            Assert.True( same, "Recognition partial paint differs from full paint at frame " + sequence );
        }

        Compare( );
        for ( var index = 1; index <= 32; index++ )
        {
            var angle = Math.Tau * index / 32;
            s.Move( ( float ) (400 + 60 * Math.Cos( angle )), ( float ) (300 + 60 * Math.Sin( angle )) );
            s.App.Tell( "Drawing " + index );
            Compare( );
        }

        s.Release( );
        Compare( );
        s.Advance( 1200 );
        Compare( );
        s.Advance( 301 );
        Compare( );
        s.Command( CommandNames.Undo );
        Compare( );
    }

    [Theory]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    [Trait( "Category", "Performance" )]
    public void ShapePenFirstFrameIsMeasuredAndLaterStrokesReuseItsNativeRaster( float scale )
    {
        FrameBudget.AssertFits( ( ) => MeasurePooledFirstFrames( scale ) );
    }

    private static FrameBudgetRound MeasurePooledFirstFrames( float scale )
    {
        const double maximumP95Ms = 12;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( ( int ) MathF.Round( 2304 * scale ), ( int ) MathF.Round( 1296 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        var s = Scenario
            .Start( size: new( 2304, 1296 ) )
            .Key( TestKeys.S );

        composer.Render( target, s.App.Build( ), s.App.State.Viewport, scale );
        var times = new System.Collections.Generic.List<double>( );
        long firstBytes = 0;
        for ( var stroke = 0; stroke < 25; stroke++ )
        {
            s
                .Press( 300, 500 )
                .Move( 300.8f, 501 );

            var started = System.Diagnostics.Stopwatch.GetTimestamp( );
            composer.Render( target, s.App.Build( ), s.App.State.Viewport, scale );
            times.Add( System.Diagnostics.Stopwatch.GetElapsedTime( started )
                .TotalMilliseconds );

            if ( stroke == 0 )
            {
                firstBytes = composer.LiveRasterAllocatedBytes;
                Assert.InRange( firstBytes, 1, 64L * 1024 * 1024 );
            }

            Assert.Equal( firstBytes, composer.LiveRasterAllocatedBytes );
            s
                .Key( TestKeys.Escape )
                .Release( );

            composer.Render( target, s.App.Build( ), s.App.State.Viewport, scale );
        }

        var pooled = times
            .Skip( 1 )
            .Order( )
            .ToArray( );

        var p95 = pooled[( int ) Math.Ceiling( pooled.Length * .95 ) - 1];

        return new( p95 < maximumP95Ms,
            $"Shape Pen scale={scale}; first live raster: {firstBytes} bytes, {times[0]:F3} ms; " +
            $"{pooled.Length} reused frames: p95={p95:F3} ms, max={pooled[^1]:F3} ms; budget < {maximumP95Ms} ms p95" );
    }

    [Theory]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    [Trait( "Category", "Performance" )]
    public void TwoThousandPointShapePenStrokeKeepsTailDamageAndMeetsTheFrameBudget( float scale )
    {
        FrameBudget.AssertFits( ( ) => MeasureLongStroke( scale ) );
    }

    private static FrameBudgetRound MeasureLongStroke( float scale )
    {
        const double maximumP95Ms = 12;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( ( int ) MathF.Round( 2304 * scale ), ( int ) MathF.Round( 1296 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        var s = Scenario
            .Start( size: new( 2304, 1296 ) )
            .Key( TestKeys.S )
            .Press( 300, 500 );

        Point2 Point( int index ) => new( 300 + index * 0.8f, 500 + 200 * MathF.Sin( index / 20f ) );

        for ( var index = 1; index <= 1960; index++ )
        {
            var point = Point( index );
            s.Move( point.X, point.Y );
        }

        composer.Render( target, s.App.Build( ), s.App.State.Viewport, scale );
        var times = new System.Collections.Generic.List<double>( );
        var builds = new System.Collections.Generic.List<double>( );
        var renders = new System.Collections.Generic.List<double>( );
        for ( var index = 1961; index <= 2000; index++ )
        {
            var point = Point( index );
            var started = System.Diagnostics.Stopwatch.GetTimestamp( );
            s.Move( point.X, point.Y );
            s.App.Tell( "Drawing " + index );
            var frame = s.App.Build( );
            var built = System.Diagnostics.Stopwatch.GetTimestamp( );
            builds.Add( System.Diagnostics.Stopwatch.GetElapsedTime( started, built )
                .TotalMilliseconds );

            var result = composer.Render( target, frame, s.App.State.Viewport, scale );
            renders.Add( System.Diagnostics.Stopwatch.GetElapsedTime( built )
                .TotalMilliseconds );

            Assert.False( result.DocumentRepainted );
            times.Add( System.Diagnostics.Stopwatch.GetElapsedTime( started )
                .TotalMilliseconds );

            var area = result.Regions.Sum( region => region.Width * region.Height );
            Assert.True( area < target.Width * ( double ) target.Height * .1, $"Live tail damaged {area} pixels" );
        }

        times.Sort( );
        builds.Sort( );
        renders.Sort( );

        return new( times[37] < maximumP95Ms,
            $"Shape Pen scale={scale}; 40 changing-chrome frames: p95={times[37]:F3} ms, max={times[^1]:F3} ms; " +
            $"build p95={builds[37]:F3}, render p95={renders[37]:F3}; budget < {maximumP95Ms} ms p95" );
    }
}
