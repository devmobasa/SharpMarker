using System.Collections.Immutable;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed class RedactionPaintingTests
{
    [Fact]
    public void PixelateAveragesEverySourcePixelIncludingPartialBlocks( )
    {
        var asset = new AssetId( new string( 'a', 64 ) );
        var png = SharpMarker.TestSupport.ScenePngBuilder.Image( 137, 121, SharpMarker.TestSupport.PngColor.Rgba,
            ( x, y ) => new SKColor( ( byte ) x, ( byte ) y, ( byte ) (80 + 80 * ((x + y) % 2)) ) );

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => png );
        using var target = new SKBitmap( 220, 180, SKColorType.Bgra8888, SKAlphaType.Premul );
        var redaction = Shape( RedactionMode.Pixelate ) with
        {
            Placement = new( new( 20, 25 ), 0 ),
            Area = new( RedactionAreaKind.Rectangle, new( 101, 79 ) ),
            Strength = 50
        };

        composer.Render( target, ComposerTests.Frame( [redaction], background: new ImageBackground( asset ) { Frame = new( 0, 0, 137, 121 ) } ),
            new( new( 220, 180 ) ) );

        // 48-pixel blocks: arithmetic means of x/y ramps; checkerboard blue = 120.
        // The last column has five pixels and the last row has 31, not 48.
        Assert.Equal( new SKColor( 43, 48, 120 ), target.GetPixel( 44, 49 ) );
        Assert.Equal( new SKColor( 91, 48, 120 ), target.GetPixel( 92, 49 ) );
        Assert.Equal( new SKColor( 118, 48, 120 ), target.GetPixel( 118, 49 ) );
        Assert.Equal( new SKColor( 43, 88, 120 ), target.GetPixel( 44, 88 ) );
        Assert.Equal( new SKColor( 91, 88, 120 ), target.GetPixel( 92, 88 ) );
        Assert.Equal( new SKColor( 118, 88, 120 ), target.GetPixel( 118, 88 ) );
    }

    [Theory]
    [InlineData( 0, 0, 0 )]
    [InlineData( 255, 255, 255 )]
    [InlineData( 255, 0, 0 )]
    public void SecureUsesAFixedOpaqueColourIndependentOfTheHiddenPixels( byte red, byte green, byte blue )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( 400, 300, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( target, ComposerTests.Frame( [Shape( RedactionMode.Secure )], background: new BoardBackground( new( red, green, blue ) ) ),
            new( new( 400, 300 ) ) );

        Assert.Equal( new SKColor( 28, 31, 38, 255 ), target.GetPixel( 100, 100 ) );
        Assert.Equal( 0, composer.RedactionUsage.Entries );
    }

    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void AVisualRedactionOverTheLiveDesktopCoversItsAreaUntilTheDesktopFreezes( RedactionMode mode )
    {
        var asset = new AssetId( new string( 'a', 64 ) );
        var png = SharpMarker.TestSupport.ScenePngBuilder.Image( 400, 300, SharpMarker.TestSupport.PngColor.Rgb, ( _, _ ) => SKColors.Blue );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => png );
        using var target = new SKBitmap( 400, 300, SKColorType.Bgra8888, SKAlphaType.Premul );
        var frame = ComposerTests.Frame( [Box( new( 255, 0, 0 ), new( 62, 62 ), new( 10, 10 ) ), Shape( mode )], background: new TransparentBackground( ) );

        composer.Render( target, frame, new( new( 400, 300 ) ) );
        Assert.Equal( new SKColor( 28, 31, 38, 255 ), target.GetPixel( 66, 66 ) );

        composer.Render( target, frame, new Viewport( new( 400, 300 ) ) { Frozen = new( asset, true ) }, forceFull: true );
        var frozen = target.GetPixel( 140, 140 );
        Assert.True( frozen is { Blue: > 200, Red: < 60 }, frozen.ToString( ) );
    }

    [Theory]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    public void BoardRedactionAtNegativeWorldCoordinatesSamplesTheVisibleBoard( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( ( int ) MathF.Round( 400 * scale ), ( int ) MathF.Round( 300 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        var shape = Shape( RedactionMode.Secure ) with { Placement = new( new( -100, -100 ), 0 ) };
        var viewport = new Viewport( new( 400, 300 ) ) { Pan = new( 200, 200 ) };
        composer.Render( target, ComposerTests.Frame( [shape], background: new BoardBackground( new( 255, 255, 255 ) ) ), viewport, scale );
        var pixel = target.GetPixel( ( int ) (130 * scale), ( int ) (130 * scale) );
        Assert.Equal( 28, pixel.Red );
        Assert.Equal( 31, pixel.Green );
        Assert.Equal( 38, pixel.Blue );
    }

    [Theory]
    [InlineData( RedactionMode.Secure )]
    [InlineData( RedactionMode.BlackOut )]
    public void SensitiveModesAreOpaqueAndContainNoDetailRegardlessOfStyleOpacity( RedactionMode mode )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( 400, 300, SKColorType.Bgra8888, SKAlphaType.Premul );
        var redaction = Shape( mode ) with
        {
            Style = Session
                    .Create( )
                    .Tools.StyleFor( Tool.Pen ) with
            {
                Opacity = .01f
            }
        };

        composer.Render( target, ComposerTests.Frame( [redaction], background: new BoardBackground( new( 255, 255, 255 ) ) ), new( new( 400, 300 ) ) );
        var color = target.GetPixel( 100, 100 );
        Assert.Equal( 255, color.Alpha );
        Assert.Equal( color, target.GetPixel( 120, 110 ) );
        if ( mode == RedactionMode.Secure )
        {
            Assert.Equal( 28, color.Red );
            Assert.Equal( 31, color.Green );
            Assert.Equal( 38, color.Blue );
        }
        else
        {
            Assert.Equal( SKColors.Black, color );
        }
    }

    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    [InlineData( RedactionMode.Secure )]
    public void OnlyShapesBelowAreProcessedAndChangingThemMatchesAFreshRepaint( RedactionMode mode )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var fresh = new FrameComposer( text );
        using var target = new SKBitmap( 400, 300, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( 400, 300, SKColorType.Bgra8888, SKAlphaType.Premul );
        var below = Box( new( 255, 0, 0 ), new( 70, 70 ), new( 50, 60 ) );
        var above = Box( new( 0, 255, 0 ), new( 95, 95 ), new( 20, 20 ) );
        var redaction = Shape( mode );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( target, ComposerTests.Frame( [below, redaction, above] ), viewport );
        Assert.Equal( new SKColor( 0, 255, 0 ), target.GetPixel( 100, 100 ) );
        var initial = target.GetPixel( 80, 80 );
        below = below with { Style = below.Style with { Fill = new( 0, 0, 255 ), Stroke = new( 0, 0, 255 ) } };
        var frame = ComposerTests.Frame( [below, redaction, above] );
        composer.Render( target, frame, viewport );
        fresh.Render( expected, frame, viewport, forceFull: true );
        Assert.Equal( expected.Bytes, target.Bytes );
        if ( mode == RedactionMode.Secure )
        {
            Assert.Equal( initial, target.GetPixel( 80, 80 ) );
        }
        else
        {
            Assert.NotEqual( initial, target.GetPixel( 80, 80 ) );
        }

        Assert.Equal( new SKColor( 0, 255, 0 ), target.GetPixel( 100, 100 ) );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void PixelBlocksStayFortyEightSourcePixelsWideAtMaximumStrength( int scale )
    {
        var asset = new AssetId( new string( 'a', 64 ) );
        var bytes = SharpMarker.TestSupport.ScenePngBuilder.Image( 200, 200, SharpMarker.TestSupport.PngColor.Rgba,
            ( x, _ ) => new SKColor( ( byte ) x, ( byte ) x, ( byte ) x ) );

        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 0, 0 ), 0 ),
            Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Image ),
            Asset = asset,
            Size = new( 200, 200 )
        };

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => bytes );
        using var target = new SKBitmap( 400 * scale, 300 * scale, SKColorType.Bgra8888, SKAlphaType.Premul );
        var shape = Shape( RedactionMode.Pixelate ) with { Strength = 50 };
        composer.Render( target, ComposerTests.Frame( [image, shape] ), new( new( 400, 300 ) ), scale );
        Assert.Equal( target.GetPixel( 60 * scale + 10, 90 * scale ), target.GetPixel( 60 * scale + 44, 90 * scale ) );
        Assert.NotEqual( target.GetPixel( 60 * scale + 44, 90 * scale ), target.GetPixel( 60 * scale + 50, 90 * scale ) );
    }

    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void VisualModesAreOpaqueEvenOverTransparentPixelsAndIgnoreLegacyOpacity( RedactionMode mode )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( 400, 300, SKColorType.Bgra8888, SKAlphaType.Premul );
        var lower = Box( new( 255, 0, 0 ), new( 80, 80 ), new( 30, 30 ) );
        var shape = Shape( mode ) with { Style = lower.Style with { Opacity = 0 } };
        composer.Render( target, ComposerTests.Frame( [lower, shape] ), new( new( 400, 300 ) ) );
        Assert.Equal( 255, target.GetPixel( 150, 120 )
            .Alpha );

        var zeroOpacity = target.Bytes;
        composer.Render( target, ComposerTests.Frame( [lower, shape with { Style = shape.Style with { Opacity = 1 } }] ), new( new( 400, 300 ) ) );
        Assert.Equal( zeroOpacity, target.Bytes );
    }

    [Theory]
    [InlineData( RedactionMode.Blur, 2f )]
    [InlineData( RedactionMode.Pixelate, 2f )]
    [InlineData( RedactionMode.Secure, 2f )]
    [InlineData( RedactionMode.BlackOut, 2f )]
    [InlineData( RedactionMode.Blur, 5f / 3f )]
    [InlineData( RedactionMode.Pixelate, 5f / 3f )]
    [InlineData( RedactionMode.Secure, 5f / 3f )]
    [InlineData( RedactionMode.BlackOut, 5f / 3f )]
    public void ImageScenesObjectsAndTransparentTargetsUseOnlyTheirOwnPrefix( RedactionMode mode, float scale )
    {
        var id = new AssetId( new string( 'b', 64 ) );
        var bytes = SharpMarker.TestSupport.ScenePngBuilder.Image( 400, 300, SharpMarker.TestSupport.PngColor.Rgba,
            ( x, y ) => (x / 8 + y / 8) % 2 == 0 ? SKColors.Red : SKColors.Blue );

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var viewport = new Viewport( new( 400, 300 ) );
        foreach ( var background in new Background[]
                 {
                     new BoardBackground( new( 250, 250, 250 ) ), new TransparentBackground( ), new ImageBackground( id ) { Frame = new( 0, 0, 400, 300 ) }
                 } )
        {
            var image = new ImageShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 0, 0 ), 0 ),
                Asset = id,
                Size = new( 400, 300 ),
                Style = Session
                    .Create( )
                    .Tools.StyleFor( Tool.Image )
            };

            var redaction = Shape( mode ) with { Area = new( RedactionAreaKind.Ellipse, new( 100, 100 ) ) };
            using var composer = new FrameComposer( text, _ => bytes );
            using var fresh = new FrameComposer( text, _ => bytes );
            using var target = new SKBitmap( ( int ) MathF.Round( 400 * scale ), ( int ) MathF.Round( 300 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
            using var expected = new SKBitmap( ( int ) MathF.Round( 400 * scale ), ( int ) MathF.Round( 300 * scale ), SKColorType.Bgra8888,
                SKAlphaType.Premul );

            var shapes = background is ImageBackground ? new Shape[] { redaction } : [image, redaction];
            composer.Render( target, ComposerTests.Frame( [.. shapes], background: background ), viewport, scale );
            redaction = redaction with { Placement = new( new( 75, 65 ), .4f ), Area = new( RedactionAreaKind.Ellipse, new( 110, 90 ) ) };
            shapes = background is ImageBackground ? [redaction] : [image, redaction];
            var frame = ComposerTests.Frame( [.. shapes], background: background );
            composer.Render( target, frame, viewport, scale );
            fresh.Render( expected, frame, viewport, scale, forceFull: true );
            Assert.Equal( expected.Bytes, target.Bytes );
            if ( mode is RedactionMode.Secure or RedactionMode.BlackOut )
            {
                Assert.Equal( target.GetPixel( ( int ) (115 * scale), ( int ) (105 * scale) ),
                    target.GetPixel( ( int ) (125 * scale), ( int ) (115 * scale) ) );

                Assert.Equal( 255, target.GetPixel( ( int ) (115 * scale), ( int ) (105 * scale) )
                    .Alpha );
            }
        }
    }

    [Fact]
    public void RedactionCacheIsBoundedAndAnAboveOnlyEditKeepsItsEntry( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( 400, 300, SKColorType.Bgra8888, SKAlphaType.Premul );
        var viewport = new Viewport( new( 400, 300 ) );
        var shape = Shape( RedactionMode.Blur );
        var above = Box( new( 0, 255, 0 ), new( 90, 90 ), new( 20, 20 ) );
        composer.Render( target, ComposerTests.Frame( [shape, above] ), viewport );
        Assert.Equal( 1, composer.RedactionUsage.Entries );
        above = above with { Placement = new( new( 95, 95 ), 0 ) };
        composer.Render( target, ComposerTests.Frame( [shape, above] ), viewport );
        Assert.Equal( 1, composer.RedactionUsage.Entries );
        for ( var index = 0; index < 10; index++ )
        {
            shape = shape with { Strength = 1 + index };
            composer.Render( target, ComposerTests.Frame( [shape] ), viewport );
        }

        Assert.InRange( composer.RedactionUsage.Entries, 1, 8 );
        Assert.InRange( composer.RedactionUsage.Bytes, 1, 64L * 1024 * 1024 );
    }

    [Fact]
    [Trait( "Category", "Performance" )]
    public void MovingAShapeAboveABlurReusesTheProcessedPrefixAndMatchesAFreshFrame( )
    {
        FrameBudget.AssertFits( MeasureAboveBlurDrag );
    }

    private static FrameBudgetRound MeasureAboveBlurDrag( )
    {
        const double maximumP95Ms = 12;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var fresh = new FrameComposer( text );
        using var target = new SKBitmap( 1200, 900, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( 1200, 900, SKColorType.Bgra8888, SKAlphaType.Premul );
        var viewport = new Viewport( new( 1200, 900 ) );
        var shape = Shape( RedactionMode.Blur ) with { Area = new( RedactionAreaKind.Rectangle, new( 900, 700 ) ) };
        var above = Box( new( 0, 255, 0 ), new( 100, 100 ), new( 20, 20 ) );
        var unchangedAbove = Box( new( 255, 0, 0 ), new( 600, 500 ), new( 20, 20 ) );
        composer.Render( target, ComposerTests.Frame( [shape, above, unchangedAbove] ), viewport );
        var times = new System.Collections.Generic.List<double>( );
        for ( var index = 1; index <= 30; index++ )
        {
            var preview = new MoveVisual( new HashSet<ShapeId> { above.Id }, new( index, index ), null );
            var frame = ComposerTests.Frame( [shape, above, unchangedAbove], preview: preview );
            var start = System.Diagnostics.Stopwatch.GetTimestamp( );
            var result = composer.Render( target, frame, viewport );
            times.Add( System.Diagnostics.Stopwatch.GetElapsedTime( start )
                .TotalMilliseconds );

            Assert.Equal( 1, composer.RedactionUsage.Entries );
            Assert.True( result.DocumentRegions.Sum( box => box.Width * box.Height ) < target.Width * target.Height * .1,
                "An edit above an unchanged blur must repaint the edit, not the entire blur." );
        }

        fresh.Render( expected,
            ComposerTests.Frame( [shape, above, unchangedAbove], preview: new MoveVisual( new HashSet<ShapeId> { above.Id }, new( 30, 30 ), null ) ), viewport,
            forceFull: true );

        Assert.Equal( expected.Bytes, target.Bytes );
        var p95 = times
            .Order( )
            .ElementAt( 28 );

        return new( p95 < maximumP95Ms,
            $"Above-only blur drag: p95={p95:F3} ms, max={times.Max( ):F3} ms; budget < {maximumP95Ms} ms p95" );
    }

    // The painter draws a pixelated image over what lies below, which matches replacing it only while that image is opaque everywhere. A
    // transparent board is not the live desktop, so the redaction is processed, over transparent pixels, rather than covered while waiting.
    [Theory]
    [InlineData( RedactionAreaKind.Rectangle, 0f, 5f / 3f )]
    [InlineData( RedactionAreaKind.Ellipse, 0f, 5f / 3f )]
    [InlineData( RedactionAreaKind.Rectangle, 0.5f, 2f )]
    [InlineData( RedactionAreaKind.Ellipse, 0.5f, 1f )]
    public void APixelatedImageCoversItsWholeInteriorOpaquelyOverTransparentPixels( RedactionAreaKind area, float rotation, float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( ( int ) MathF.Round( 400 * scale ), ( int ) MathF.Round( 300 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        var size = new Size2( 120.3f, 90.6f );
        var shape = Shape( RedactionMode.Pixelate ) with { Placement = new( new( 60.4f, 70.7f ), rotation ), Area = new( area, size ), Strength = 30 };
        var transparentBoard = new BoardBackground( new Rgba( 0, 0, 0, 0 ) );

        composer.Render( target, ComposerTests.Frame( [shape], background: transparentBoard ), new( new( 400, 300 ) ), scale );

        Assert.Equal( 1, composer.RedactionUsage.Entries );
        Assert.True( shape
            .Placement.Transform( new( 0, 0, size.Width, size.Height ) )
            .TryInverse( out var toLocal ) );

        var inside = 0;
        for ( var y = 0; y < target.Height; y++ )
        {
            for ( var x = 0; x < target.Width; x++ )
            {
                var local = toLocal.Transform( new Point2( (x + 0.5f) / scale, (y + 0.5f) / scale ) );
                if ( IsWellInside( local, size, area, 2 / scale ) )
                {
                    Assert.Equal( 255, target.GetPixel( x, y ).Alpha );
                    inside++;
                }
            }
        }

        Assert.True( inside > 1000 );
    }

    /// <summary>Whether a point in the area's own coordinates lies at least <paramref name="margin"/> inside it.</summary>
    private static bool IsWellInside( Point2 local, Size2 size, RedactionAreaKind area, float margin )
    {
        var dx = local.X - size.Width / 2;
        var dy = local.Y - size.Height / 2;
        var a = size.Width / 2 - margin;
        var b = size.Height / 2 - margin;
        if ( area == RedactionAreaKind.Ellipse )
        {
            return dx * dx / (a * a) + dy * dy / (b * b) <= 1;
        }

        return MathF.Abs( dx ) <= a && MathF.Abs( dy ) <= b;
    }

    internal static RedactionShape Shape( RedactionMode mode ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 60, 60 ), 0 ),
        Style = Session
            .Create( )
            .Tools.StyleFor( Tool.Pen ),
        Area = new( RedactionAreaKind.Rectangle, new( 100, 100 ) ),
        Mode = mode,
        Strength = 12
    };

    private static RectangleShape Box( Rgba color, Point2 origin, Size2 size ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( origin, 0 ),
        Size = size,
        Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Pen ) with
        {
            Fill = color,
            Stroke = color,
            Width = 1
        }
    };
}
