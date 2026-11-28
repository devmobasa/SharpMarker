using SharpMarker.Domain;
using SharpMarker.Services.Capture;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed class AnnotatedDesktopCaptureTests
{
    private static readonly CaptureGeometry Output = new( "TEST", 100, 200, 100, 80, 200,
        160 );

    [Theory]
    [InlineData( false, true )]
    [InlineData( true, false )]
    public async Task AVerifiedDirectReadCannotCertifyAnUnverifiedOrMissingRetainedFreeze( bool verified, bool available )
    {
        var frozen = new AssetId( new string( 'a', 64 ) );
        var old = CapturePixels.Png( FakeDesktopCapture.Solid( 200, 160, 0, 255, 0 ) )!;
        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 ), true, null, Output: Output ) );
        var capture = new AnnotatedDesktopCapture( direct, WithInk( ), new( new( 100, 80 ) ) { Zoom = 2, Frozen = new( frozen, verified ) }, Output,
            id => id == frozen && available ? ( ReadOnlyMemory<byte>? ) old : null );

        var result = await new CaptureService( direct: capture ).CaptureAsync( Output, "full", TestContext.Current.CancellationToken );
        Assert.Null( result.Pixels );
        Assert.False( result.Success );
        Assert.Contains( "Frozen zoom image", result.Failure?.Format( UiText.English ), StringComparison.Ordinal );
    }

    [Fact]
    public async Task RawAcquisitionRestoresTheOverlayBeforeDrawingCompositionAndEncoding( )
    {
        var acquired = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var restored = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var lifecycle = new AcquisitionLifecycle( async stop =>
        {
            acquired.SetResult( );
            await restored.Task.WaitAsync( stop );
        }, _ => throw new InvalidOperationException( "No portal" ) );

        var capture = new AnnotatedDesktopCapture( new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 ), true, null ) ), WithInk( ),
            new( new( 100, 80 ) ), Output, _ => null, lifecycle: lifecycle );

        var work = capture.CaptureAsync( TimeSpan.FromSeconds( 1 ), TestContext.Current.CancellationToken );
        try
        {
            Assert.Same( acquired.Task, await Task
                .WhenAny( acquired.Task, work )
                .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );

            Assert.False( work.IsCompleted );
        }
        finally
        {
            restored.TrySetResult( );
        }

        Assert.NotNull( (await work).Pixels );
    }

    /// <summary>A session whose active page has a red square, 20 across, at <paramref name="left"/> and 20 down.</summary>
    private static Session WithInk( float left = 20 )
    {
        var session = Session.Create( );
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( left, 20 ), 0 ),
            Size = new( 20, 20 ),
            Style = session.Tools.StyleFor( Tool.Rectangle ) with { Stroke = new( 255, 0, 0 ), Fill = new( 255, 0, 0 ) }
        };

        return session with
        {
            Document = session.Document with
            {
                Scenes =
                [
                    .. session.Document.Scenes.Select( scene => scene.Id == session.Document.ActiveScene ? scene with { Shapes = [shape] } : scene )
                ]
            }
        };
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task FullScreenshotCompositesCommittedInkOverTheVerifiedFreshOrRetainedDesktop( bool retained )
    {
        var pixels = FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 );
        var direct = new FakeDesktopCapture( new( pixels, true, null, Output: Output ) );
        var frozen = new AssetId( new string( 'd', 64 ) );
        var png = CapturePixels.Png( FakeDesktopCapture.Solid( 200, 160, 0, 255, 0 ) )!;
        var view = new Viewport( new( 100, 80 ) ) { Frozen = retained ? new( frozen, true ) : null };
        var capture = new AnnotatedDesktopCapture( direct, WithInk( ), view, Output, id => id == frozen ? ( ReadOnlyMemory<byte>? ) png : null );
        var result = await capture.CaptureAsync( TimeSpan.FromSeconds( 1 ), TestContext.Current.CancellationToken );
        using var image = SKBitmap.Decode( CapturePixels.Png( result.Pixels!.Value ) );
        Assert.True( result.Verified );
        Assert.Equal( SKColors.Red, image.GetPixel( 60, 60 ) );
        Assert.Equal( retained ? SKColors.Lime : SKColors.Blue, image.GetPixel( 10, 10 ) );
        Assert.Equal( Output, result.Output );
        Assert.Equal( 1, direct.Calls );
    }

    /// <summary>
    /// A picture of all monitors stitches every monitor taking part, each with its own part of the canvas drawn on it: the square at 120
    /// lies on RIGHT, which shows the canvas from 100, and none of it on the toolbar's TEST.
    /// </summary>
    [Fact]
    public async Task APictureOfAllMonitorsDrawsEachMonitorsPartOfTheCanvasOverIt( )
    {
        var right = new CaptureGeometry( "RIGHT", 200, 200, 100, 80, 200, 160 );
        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 ), true, null, Output: Output ) );
        direct.Outputs["RIGHT"] = new( FakeDesktopCapture.Solid( 200, 160, 0, 255, 0 ), true, null, Output: right );
        var view = new MonitorView( "RIGHT", new( new( 100, 80 ) ) { SurfaceOffset = new( 100, 0 ) }, null );
        var capture = new AnnotatedDesktopCapture( direct, WithInk( left: 120 ), new( new( 100, 80 ) ), Output, _ => null, others: [view] );

        var result = await new CaptureService( direct: capture ).CaptureAsync( Output, "monitors", TestContext.Current.CancellationToken, [right] );

        using var image = SKBitmap.Decode( CapturePixels.Png( result.Pixels!.Value ) );
        Assert.Equal( (400, 160), (image.Width, image.Height) );
        Assert.Equal( SKColors.Red, image.GetPixel( 260, 60 ) );
        Assert.Equal( SKColors.Lime, image.GetPixel( 360, 60 ) );
        Assert.Equal( SKColors.Blue, image.GetPixel( 60, 60 ) );
        Assert.Equal( new string?[] { null, "RIGHT" }, direct.Requested );
    }

    /// <summary>Another monitor that shows its frozen tile cannot be drawn over its live read, which no longer matches what it shows.</summary>
    [Fact]
    public async Task AMonitorShowingItsFrozenTileIsNotDrawnOverItsLiveRead( )
    {
        var right = new CaptureGeometry( "RIGHT", 200, 200, 100, 80, 200, 160 );
        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 ), true, null, Output: Output ) );
        direct.Outputs["RIGHT"] = new( FakeDesktopCapture.Solid( 200, 160, 0, 255, 0 ), true, null, Output: right );
        var tile = new FrozenBackground( new( new string( 'b', 64 ) ), true );
        var view = new MonitorView( "RIGHT", new( new( 100, 80 ) ) { SurfaceOffset = new( 100, 0 ), Frozen = tile }, null );
        var capture = new AnnotatedDesktopCapture( direct, WithInk( left: 120 ), new( new( 100, 80 ) ), Output, _ => null, others: [view] );

        var read = await capture.CaptureAsync( TimeSpan.FromSeconds( 1 ), TestContext.Current.CancellationToken, "RIGHT" );

        Assert.Null( read.Pixels );
        Assert.Contains( "Frozen zoom image", read.Failure?.Format( UiText.English ), StringComparison.Ordinal );
    }

    [Fact]
    public async Task WindowCropAndCrossOutputStitchKeepInkOnlyOnTheOverlaysOutput( )
    {
        var pixels = FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 );
        var other = new CaptureGeometry( "LEFT", 0, 200, 100, 80, 200,
            160 );

        var direct = new FakeDesktopCapture( new( pixels, true, null, Output: Output ) );
        direct.Outputs["LEFT"] = new( FakeDesktopCapture.Solid( 200, 160, 0, 255, 0 ), true, null, Output: other );
        var capture = new AnnotatedDesktopCapture( direct, WithInk( ), new( new( 100, 80 ) ), Output, _ => null );
        var result = await CaptureService.DirectAsync( capture, Output, [other], new Rect2( 80, 210, 150, 250 ), TestContext.Current.CancellationToken );
        using var image = SKBitmap.Decode( CapturePixels.Png( result!.Pixels!.Value ) );
        Assert.Equal( (140, 80), (image.Width, image.Height) );
        Assert.Equal( SKColors.Lime, image.GetPixel( 10, 40 ) );
        Assert.Equal( SKColors.Red, image.GetPixel( 100, 40 ) );
        Assert.Equal( SKColors.Blue, image.GetPixel( 50, 5 ) );
        Assert.Equal( new string?[] { null, "LEFT" }, direct.Requested );
    }

    [Fact]
    public async Task UnverifiedReadsAreNotCompositedAndCancellationStillPropagates( )
    {
        var pixels = FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 );
        var read = new DirectCaptureResult( pixels, false, new DiagnosticWorkerNotice( "Unverified" ) );
        var capture = new AnnotatedDesktopCapture( new FakeDesktopCapture( read ), WithInk( ), new( new( 100, 80 ) ), Output,
            _ => throw new InvalidOperationException( "Must not render" ) );

        Assert.Same( read, await capture.CaptureAsync( TimeSpan.FromSeconds( 1 ), TestContext.Current.CancellationToken ) );
        await Assert.ThrowsAsync<OperationCanceledException>( ( ) => capture.CaptureAsync( TimeSpan.FromSeconds( 1 ), new CancellationToken( true ) ) );
    }

    [Theory]
    [InlineData( 255 )]
    [InlineData( 128 )]
    public async Task BoardScreenshotsKeepTheirCanvasInkAndTheDesktopUnderTransparency( byte alpha )
    {
        var session = WithInk( );
        session = session with
        {
            Document = session.Document with
            {
                Boards =
                [
                    .. session.Document.Boards.Select( board =>
                        board.Id == session.Document.Active.Board ? board with { Look = BoardLook.Solid( new( 255, 255, 255, alpha ) ) } : board )
                ]
            }
        };

        var capture = new AnnotatedDesktopCapture( new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 ), true, null ) ), session,
            new( new( 100, 80 ) ), Output, _ => null );

        var result = await capture.CaptureAsync( TimeSpan.FromSeconds( 1 ), TestContext.Current.CancellationToken );
        using var image = SKBitmap.Decode( CapturePixels.Png( result.Pixels!.Value ) );
        Assert.Equal( new SKColor( alpha, alpha, 255 ), image.GetPixel( 10, 10 ) );
        Assert.Equal( SKColors.Red, image.GetPixel( 60, 60 ) );
    }
}
