using System.Buffers;
using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Rendering;
using Wayscriber.Services.Capture;
using Wayscriber.Services.Clipboard;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class FastPngCapturePipelineTests
{
    private const int BytesPerPixel = 4;

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RenderDrawingsCropMatchesPrepareDrawingsPixelForPixel( bool board )
    {
        var desktop = PatternDesktop( 120, 90 );
        var frozen = new AssetId( new string( 'e', 64 ) );
        var session = board ? Session.Create( start: BoardId.Whiteboard ) : Session.Create( );
        var rectangle = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 18, 16 ), 0 ),
            Size = new( 30, 24 ),
            Style = session.Tools.StyleFor( Tool.Rectangle ) with { Stroke = new( 255, 0, 0 ), Fill = new( 255, 0, 0 ) }
        };

        session = session with
        {
            Document = session.Document with
            {
                Scenes =
                [
                    .. session.Document.Scenes.Select( scene => scene.Id == session.Document.ActiveScene ? scene with { Shapes = [rectangle] } : scene )
                ]
            }
        };

        var viewport = new Viewport( new( 80, 60 ) )
        {
            Zoom = 2,
            Pan = new( -12, -8 ),
            Frozen = new( frozen, true )
        };

        var region = new Rect2( 10, 10, 62, 50 );
        ReadOnlyMemory<byte>? ThrowingReader( AssetId _ ) => throw new InvalidOperationException( "Frozen PNG must not be requested" );

        var (direct, failure) = RegionReviewPreparation.RenderDrawingsCrop( desktop, session, viewport, region, ThrowingReader,
            TestContext.Current.CancellationToken, hasFrozenAsset: id => id == frozen );

        var review = RegionReviewPreparation.Prepare( desktop, session, viewport, region, ThrowingReader, true,
            TestContext.Current.CancellationToken, hasFrozenAsset: id => id == frozen );

        Assert.Null( failure );
        var pixels = Assert.NotNull( direct );
        var encoded = CapturePixels.Encode( pixels, "png" );
        Assert.NotNull( encoded );
        Assert.NotNull( review.Region?.Drawings );
        using var expected = SKBitmap.Decode( review.Region.Drawings.Png.Span );
        using var actual = SKBitmap.Decode( encoded );

        Assert.Equal( (expected.Width, expected.Height), (actual.Width, actual.Height) );
        Assert.Equal( expected.Bytes, actual.Bytes );
    }

    [Fact]
    public void RenderDrawingsCropReusesRawDesktopWhenEmptyLiveSceneHasNoColourProfile( )
    {
        var desktop = PatternDesktop( 100, 80 );
        var frozen = new AssetId( new string( 'f', 64 ) );
        var viewport = new Viewport( new( 100, 80 ) ) { Frozen = new( frozen, true ) };

        var (direct, failure) = RegionReviewPreparation.RenderDrawingsCrop( desktop, Session.Create( ), viewport, new( 10, 12, 60, 52 ),
            _ => throw new InvalidOperationException( "No assets should be read" ), TestContext.Current.CancellationToken,
            hasFrozenAsset: id => id == frozen );

        Assert.Null( failure );
        var pixels = Assert.NotNull( direct );
        var expected = Assert.NotNull( CapturePixels.Crop( desktop, new PixelCrop( 10, 12, 60, 52 ) ) );
        Assert.Equal( (expected.Width, expected.Height), (pixels.Width, pixels.Height) );
        Assert.True( expected.Bgra.Span.SequenceEqual( pixels.Bgra.Span ) );
    }

    [Fact]
    public void RenderDrawingsCropReportsMissingDrawingImageNotice( )
    {
        var desktop = FakeDesktopCapture.Solid( 40, 40, 255, 0, 0 );
        var frozen = new AssetId( new string( 'b', 64 ) );
        var missing = new AssetId( new string( 'c', 64 ) );
        var session = Session.Create( );
        session = session with
        {
            Document = session.Document with
            {
                Assets = session.Document.Assets.Add( missing, new( missing, "image/png", 10, 10, 100 ) ),
                Scenes =
                [
                    session.Document.Active with
                    {
                        Shapes =
                        [
                            new ImageShape
                            {
                                Id = ShapeId.New( ),
                                Asset = missing,
                                Placement = new( default, 0 ),
                                Size = new( 10, 10 ),
                                Style = session.Tools.StyleFor( Tool.Image )
                            }
                        ]
                    }
                ]
            }
        };

        var viewport = new Viewport( new( 40, 40 ) ) { Frozen = new( frozen, true ) };

        var (direct, failure) = RegionReviewPreparation.RenderDrawingsCrop( desktop, session, viewport, new( 0, 0, 20, 20 ), _ => null,
            TestContext.Current.CancellationToken, hasFrozenAsset: id => id == frozen );

        Assert.Null( direct );
        Assert.Contains( "Image missing", failure?.Format( UiText.English ), StringComparison.Ordinal );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ScreenTextServiceCopyAsyncCropsDirectlyFromRasterPixels( )
    {
        var screen = PatternDesktop( 80, 60 );
        using var engine = new StandInTool( "cat > \"$0.png\"\nprintf '  Direct pixels \\n'\n" );
        using var copy = new StandInTool( "cat > \"$0.clip\"\n" );
        var service = new ScreenTextService( NullLogger.Instance, TimeProvider.System, engine: engine.Path,
            clipboard: new ClipboardService( TimeProvider.System, writer: copy.Path ) );

        var result = await service.CopyAsync( screen, new( 5, 5, 25, 15 ), new( 40, 30 ), "eng", TestContext.Current.CancellationToken );

        Assert.Equal( new ScreenTextResult( ScreenTextOutcome.Copied, 13 ), result );
        Assert.Equal( "Direct pixels", File.ReadAllText( copy.Path + ".clip" ) );

        using var crop = SKBitmap.Decode( engine.Path + ".png" );
        Assert.Equal( (40, 20), (crop.Width, crop.Height) );
        var expected = CapturePixels.Crop( screen, new PixelCrop( 10, 10, 50, 30 ) )!.Value;
        using var expectedBitmap = SKBitmap.Decode( CapturePixels.Png( expected ) );
        Assert.Equal( expectedBitmap.Bytes, crop.Bytes );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ScreenTextServiceCopyAsyncRejectsInvalidPixelBuffersWithoutStartingEngine( )
    {
        using var engine = new StandInTool( "touch \"$0.started\"\n" );
        using var copy = new StandInTool( "cat > \"$0.clip\"\n" );
        var service = new ScreenTextService( NullLogger.Instance, TimeProvider.System, engine: engine.Path,
            clipboard: new ClipboardService( TimeProvider.System, writer: copy.Path ) );

        var result = await service.CopyAsync( new RasterPixels( 40, 30, new byte[4] ), new( 0, 0, 10, 10 ), new( 40, 30 ), "eng",
            TestContext.Current.CancellationToken );

        Assert.Equal( ScreenTextOutcome.NoPixels, result.Outcome );
        Assert.False( File.Exists( engine.Path + ".started" ) );
    }

    [Fact]
    public void ZoomedRenderOverDesktopPixelOverloadMatchesPngOverload( )
    {
        var desktop = PatternDesktop( 160, 120 );
        var desktopPng = CapturePixels.Png( desktop )!;
        var desktopId = new AssetId( new string( 'd', 64 ) );
        var session = Session.Create( );
        var box = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 30, 25 ), 0 ),
            Size = new( 25, 20 ),
            Style = session.Tools.StyleFor( Tool.Rectangle ) with { Stroke = new( 255, 0, 0 ), Fill = new( 255, 0, 0 ) }
        };

        var scene = session.Document.Active with { Shapes = [box] };
        var viewport = new Viewport( new( 160, 120 ) ) { Zoom = 2, Pan = new( -35, -20 ), Frozen = new( desktopId, true ) };
        var toPixels = Affine2.Scale( 1, 1 );

        var actualPixels = DocumentRaster.RenderOverDesktop( scene, viewport, toPixels, desktopId, desktop, _ => null, _ => null,
            antialiasing: false, TestContext.Current.CancellationToken, colors: null );

        var expectedPng = DocumentRaster.RenderOverDesktop( scene, viewport, desktop.Width, desktop.Height, toPixels, desktopId,
            id => id == desktopId ? desktopPng : null, _ => null, antialiasing: false, TestContext.Current.CancellationToken, colors: null );

        using var expected = SKBitmap.Decode( expectedPng );
        using var actual = SKBitmap.Decode( CapturePixels.Png( actualPixels ) );
        Assert.Equal( (expected.Width, expected.Height), (actual.Width, actual.Height) );
        Assert.Equal( expected.Bytes, actual.Bytes );
    }

    [Fact]
    public void CapturePixelsEncodeMatchesForPinnedArrayAndNonArrayMemory( )
    {
        var source = PatternDesktop( 64, 48 );
        using var owner = new NonArrayMemoryManager( source.Bgra.ToArray( ) );
        var nonArray = new RasterPixels( source.Width, source.Height, owner.Memory );

        var pinnedPng = CapturePixels.Encode( source, "png" );
        var fallbackPng = CapturePixels.Encode( nonArray, "png" );
        var pinnedJpeg = CapturePixels.Encode( source, "jpg" );
        var fallbackJpeg = CapturePixels.Encode( nonArray, "jpg" );

        Assert.NotNull( pinnedPng );
        Assert.NotNull( fallbackPng );
        Assert.NotNull( pinnedJpeg );
        Assert.NotNull( fallbackJpeg );
        Assert.Equal( pinnedPng, fallbackPng );
        Assert.Equal( pinnedJpeg, fallbackJpeg );
    }

    [Fact]
    public void FastPngEncodingProducesValidLosslessOutputAndRunsFasterThanDefault( )
    {
        const int Width = 1280;
        const int Height = 720;
        var pixels = PatternDesktop( Width, Height );
        using var space = SKColorSpace.CreateSrgb( );
        var info = new SKImageInfo( Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul, space );

        // Warm both encoders before measuring.
        _ = CapturePixels.Png( pixels );
        using ( var warmImage = SKImage.FromPixelCopy( info, pixels.Bgra.Span ) )
        {
            using var warmDefault = warmImage.Encode( SKEncodedImageFormat.Png, 100 );
            Assert.NotNull( warmDefault );
        }

        var fastWatch = Stopwatch.StartNew( );
        var fastPng = CapturePixels.Png( pixels );
        fastWatch.Stop( );
        Assert.NotNull( fastPng );

        var defaultWatch = Stopwatch.StartNew( );
        byte[] defaultPng;
        using ( var image = SKImage.FromPixelCopy( info, pixels.Bgra.Span ) )
        {
            using var encoded = image.Encode( SKEncodedImageFormat.Png, 100 );
            defaultPng = encoded.ToArray( );
        }

        defaultWatch.Stop( );

        using var fastBitmap = SKBitmap.Decode( fastPng );
        using var defaultBitmap = SKBitmap.Decode( defaultPng );
        Assert.Equal( (Width, Height), (fastBitmap.Width, fastBitmap.Height) );
        Assert.Equal( defaultBitmap.Bytes, fastBitmap.Bytes );
        Assert.True( fastWatch.Elapsed < defaultWatch.Elapsed,
            $"Expected fast PNG ({fastWatch.Elapsed.TotalMilliseconds:F1} ms) to beat default ({defaultWatch.Elapsed.TotalMilliseconds:F1} ms)." );
    }

    private static RasterPixels PatternDesktop( int width, int height )
    {
        var bytes = new byte[width * height * BytesPerPixel];
        for ( var y = 0; y < height; y++ )
        {
            for ( var x = 0; x < width; x++ )
            {
                var offset = (y * width + x) * BytesPerPixel;
                bytes[offset] = ( byte ) (x * 3 + y);
                bytes[offset + 1] = ( byte ) (x + y * 2);
                bytes[offset + 2] = ( byte ) ((x ^ y) * 5);
                bytes[offset + 3] = 255;
            }
        }

        return new( width, height, bytes );
    }

    private sealed class NonArrayMemoryManager( byte[] data ) : MemoryManager<byte>
    {
        public override Span<byte> GetSpan( ) => data.AsSpan( );

        public override MemoryHandle Pin( int elementIndex = 0 ) => throw new NotSupportedException( );

        public override void Unpin( ) { }

        protected override void Dispose( bool disposing ) { }
    }
}
