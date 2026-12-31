using System.Collections.Immutable;
using System.Diagnostics;
using SkiaSharp;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Rendering.Painters;
using Wayscriber.TestSupport;

namespace Wayscriber.Rendering.Tests;

/// <summary>
/// Guards the compact redaction cache, zero-LOH-copy image decoding, and frame-rasterizer prefix caching guarantees and provides repeatable
/// measurement benchmarks.
/// </summary>
public sealed class RasterizerAndRedactionTests( ITestOutputHelper output )
{
    private const int BytesPerPixel = 4;

    [Fact]
    public void PixelateRedactionCachesCompactBlockImageInsteadOfFullResolutionOutput( )
    {
        const int Width = 800;
        const int Height = 600;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul );
        var pixelate = RedactionPaintingTests.Shape( RedactionMode.Pixelate ) with
        {
            Placement = new( default, 0 ),
            Area = new( RedactionAreaKind.Rectangle, new( Width, Height ) ),
            Strength = 50
        };

        composer.Render( target, ComposerTests.Frame( [pixelate] ), new( new( Width, Height ) ) );

        Assert.Equal( 1, composer.RedactionUsage.Entries );
        Assert.InRange( composer.RedactionUsage.Bytes, 1, 16 * 1024 );
        Assert.True( RedactionFilter.FilterBytes( pixelate, 1 ) < 2L * Width * Height * BytesPerPixel );
    }

    [Fact]
    public void DecodeImageMatchesDecodeAndInvokesReserveOnceBeforeAllocating( )
    {
        var png = ScenePngBuilder.Image( 128, 96, PngColor.Rgba, ( x, y ) => new SKColor( ( byte ) (x * 2), ( byte ) (y * 2), 140, 220 ) );
        var token = TestContext.Current.CancellationToken;
        var reserved = 0;
        var disposed = 0;
        (int Width, int Height) measured = default;

        using var image = RasterDecoder.DecodeImage( png, token, size =>
        {
            reserved++;
            measured = size;

            return new ActionDispose( ( ) => disposed++ );
        } );

        var decoded = RasterDecoder.Decode( png, token );

        Assert.NotNull( image );
        Assert.NotNull( decoded );
        var expected = decoded.Value;
        Assert.Equal( 1, reserved );
        Assert.Equal( 1, disposed );
        Assert.Equal( (128, 96), measured );
        Assert.Equal( (expected.Width, expected.Height), (image.Width, image.Height) );

        var actual = new byte[image.Width * image.Height * BytesPerPixel];
        using var pixmap = image.PeekPixels( );
        Assert.NotNull( pixmap );
        pixmap.GetPixelSpan( ).CopyTo( actual );

        Assert.True( expected.Bgra.Span.SequenceEqual( actual ) );
    }

    [Fact]
    public void DecodeImageReturnsNullWithoutReservingForInvalidInputAndHonoursCancellation( )
    {
        var reserved = 0;
        var invalid = RasterDecoder.DecodeImage( new byte[] { 1, 2, 3, 4, 5, 6 }, TestContext.Current.CancellationToken, _ =>
        {
            reserved++;

            return new ActionDispose( ( ) => { } );
        } );

        Assert.Null( invalid );
        Assert.Equal( 0, reserved );

        using var cancelled = new CancellationTokenSource( );
        cancelled.Cancel( );
        var png = ScenePngBuilder.Image( 16, 16, PngColor.Rgb, ( _, _ ) => SKColors.Blue );

        Assert.Throws<OperationCanceledException>( ( ) => RasterDecoder.DecodeImage( png, cancelled.Token ) );
    }

    [Fact]
    public void FrameRasterizerMatchesFreshRenderPixelsAcrossAppendedPressureReplayAndRedactionToggle( )
    {
        const int Width = 320;
        const int Height = 200;
        var token = TestContext.Current.CancellationToken;
        var colors = InkColors.For( ColorProfile.Print, StrokeHalo.Auto );
        var font = ComposerTests.Font( );
        var view = new Viewport( new( Width, Height ) );
        var backdrop = Backdrop.Of( BoardLook.Solid( new( 245, 244, 240 ) ), new InheritBackground( ) );
        var style = ToolSettings
            .Create( )
            .StyleFor( Tool.Pen ) with
        {
            Stroke = new( 210, 40, 30 ),
            Width = 6
        };

        var shapes = ImmutableArray.CreateBuilder<Shape>( );
        for ( var index = 0; index < 12; index++ )
        {
            shapes.Add( PressureStroke( index, 14, style ) );
        }

        using var rasterizer = DocumentRaster.CreateFrameRasterizer( _ => null, _ => null, primaryFont: font, antialiasing: true, stop: token,
            colors: colors );

        var buffer = new byte[Width * Height * BytesPerPixel];
        var baseShapes = shapes.ToImmutable( );
        var activeId = ShapeId.New( );
        for ( var step = 0; step < 12; step++ )
        {
            var frameShapes = step switch
            {
                < 5 => baseShapes.Add( GrowingStroke( activeId, step + 3, style ) ),
                5 => baseShapes.Add( GrowingStroke( activeId, 8, style ) ),
                6 => baseShapes
                    .Add( GrowingStroke( activeId, 8, style ) )
                    .Add( RedactionPaintingTests.Shape( RedactionMode.Pixelate ) ),
                7 => baseShapes
                    .Add( GrowingStroke( activeId, 8, style ) )
                    .Add( RedactionPaintingTests.Shape( RedactionMode.Secure ) ),
                _ => baseShapes
                    .Add( GrowingStroke( activeId, 8, style ) )
                    .Add( PressureStroke( step + 20, step, style ) )
            };

            var scene = Scene.Create( "Replay" ) with { Shapes = frameShapes };
            rasterizer.RenderTo( scene, backdrop, view, Width, Height, 1, buffer );
            var expected = DocumentRaster.RenderPixels( scene, backdrop, view, Width, Height, 1, _ => null, _ => null, primaryFont: font,
                antialiasing: true, stop: token, colors: colors );

            Assert.True( expected.Bgra.Span.SequenceEqual( buffer ), $"Mismatch at replay step {step}" );
        }
    }

    [Fact]
    [Trait( "Category", "Measurement" )]
    public void MeasureFrameRasterizerPrefixReplay( )
    {
        const int Width = 1280;
        const int Height = 720;
        const int PrefixStrokes = 80;
        const int ReplayFrames = 40;
        var token = TestContext.Current.CancellationToken;
        var font = ComposerTests.Font( );
        var view = new Viewport( new( Width, Height ) );
        var backdrop = Backdrop.Of( BoardLook.Solid( new( 248, 249, 252 ) ), new InheritBackground( ) );
        var style = ToolSettings
            .Create( )
            .StyleFor( Tool.Pen ) with
        {
            Stroke = new( 35, 90, 210 ),
            Width = 5
        };

        var prefix = ImmutableArray.CreateBuilder<Shape>( PrefixStrokes );
        for ( var index = 0; index < PrefixStrokes; index++ )
        {
            prefix.Add( PressureStroke( index, 24, style ) );
        }

        var fixedPrefix = prefix.ToImmutable( );
        var activeId = ShapeId.New( );
        var scenes = new Scene[ReplayFrames];
        for ( var frame = 0; frame < ReplayFrames; frame++ )
        {
            scenes[frame] = Scene.Create( "Bench" ) with { Shapes = fixedPrefix.Add( GrowingStroke( activeId, frame + 4, style ) ) };
        }

        var buffer = new byte[Width * Height * BytesPerPixel];
        using var rasterizer = DocumentRaster.CreateFrameRasterizer( _ => null, _ => null, primaryFont: font, stop: token );
        rasterizer.RenderTo( scenes[0], backdrop, view, Width, Height, 1, buffer );

        var cachedStart = Stopwatch.GetTimestamp( );
        for ( var frame = 0; frame < ReplayFrames; frame++ )
        {
            rasterizer.RenderTo( scenes[frame], backdrop, view, Width, Height, 1, buffer );
        }

        var cachedMs = Stopwatch.GetElapsedTime( cachedStart ).TotalMilliseconds;

        var freshStart = Stopwatch.GetTimestamp( );
        for ( var frame = 0; frame < ReplayFrames; frame++ )
        {
            DocumentRaster.RenderPixels( scenes[frame], backdrop, view, Width, Height, 1, _ => null, _ => null, primaryFont: font, stop: token );
        }

        var freshMs = Stopwatch.GetElapsedTime( freshStart ).TotalMilliseconds;
        var speedup = freshMs / cachedMs;
        output.WriteLine( $"Replay ({ReplayFrames} frames, {PrefixStrokes} strokes): cached={cachedMs:F1} ms, fresh={freshMs:F1} ms, speedup={speedup:F2}x" );
    }

    [Fact]
    [Trait( "Category", "Measurement" )]
    public void MeasureDecodeImageAndPixelateSavings( )
    {
        var token = TestContext.Current.CancellationToken;
        var png = ScenePngBuilder.Image( 1920, 1080, PngColor.Rgba, ( x, y ) => new SKColor( ( byte ) x, ( byte ) y, 160 ) );

        var beforeOld = GC.GetAllocatedBytesForCurrentThread( );
        var pixels = RasterDecoder.Decode( png, token );
        var oldBytes = GC.GetAllocatedBytesForCurrentThread( ) - beforeOld;
        Assert.NotNull( pixels );

        var beforeNew = GC.GetAllocatedBytesForCurrentThread( );
        using var image = RasterDecoder.DecodeImage( png, token );
        var newBytes = GC.GetAllocatedBytesForCurrentThread( ) - beforeNew;
        Assert.NotNull( image );

        const int Width = 1920;
        const int Height = 1080;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul );
        var pixelate = RedactionPaintingTests.Shape( RedactionMode.Pixelate ) with
        {
            Placement = new( default, 0 ),
            Area = new( RedactionAreaKind.Rectangle, new( Width, Height ) ),
            Strength = 50
        };

        composer.Render( target, ComposerTests.Frame( [pixelate] ), new( new( Width, Height ) ) );
        var cachedBytes = composer.RedactionUsage.Bytes;
        var fullBytes = ( long ) Width * Height * BytesPerPixel;
        output.WriteLine( $"Decode 1080p managed alloc: Decode={oldBytes:N0} B, DecodeImage={newBytes:N0} B" );
        output.WriteLine( $"Pixelate 1080p cached: compact={cachedBytes:N0} B vs full={fullBytes:N0} B ({( double ) fullBytes / cachedBytes:F0}x smaller)" );
    }

    private static StrokeShape PressureStroke( int seed, int count, Style style )
    {
        var points = ImmutableArray.CreateBuilder<Point2>( count );
        var pressure = ImmutableArray.CreateBuilder<float>( count );
        var y = 20 + seed % 14 * 12;
        for ( var index = 0; index < count; index++ )
        {
            points.Add( new Point2( 16 + index * 12 + seed % 7 * 4, y + MathF.Sin( index * 0.5f + seed ) * 8 ) );
            pressure.Add( 0.3f + 0.65f * ((index + seed) % 5 / 4f) );
        }

        return new( )
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = style,
            Points = points.MoveToImmutable( ),
            Pressure = pressure.MoveToImmutable( ),
            Kind = StrokeKind.Pen
        };
    }

    private static StrokeShape GrowingStroke( ShapeId id, int count, Style style )
    {
        var points = ImmutableArray.CreateBuilder<Point2>( count );
        var pressure = ImmutableArray.CreateBuilder<float>( count );
        for ( var index = 0; index < count; index++ )
        {
            points.Add( new Point2( 24 + index * 7, 140 + MathF.Cos( index * 0.35f ) * 22 ) );
            pressure.Add( 0.4f + 0.5f * (index % 4 / 3f) );
        }

        return new( )
        {
            Id = id,
            Placement = default,
            Style = style,
            Points = points.MoveToImmutable( ),
            Pressure = pressure.MoveToImmutable( ),
            Kind = StrokeKind.Pen
        };
    }

    private sealed class ActionDispose( Action onDispose ) : IDisposable
    {
        public void Dispose( ) => onDispose( );
    }
}
