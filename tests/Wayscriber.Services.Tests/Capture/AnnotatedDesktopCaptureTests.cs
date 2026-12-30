using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Services.Capture;

namespace Wayscriber.Services.Tests;

public sealed class AnnotatedDesktopCaptureTests
{
    private const string Restored = nameof( Restored );

    private const string Drawn = nameof( Drawn );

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
        var drawings = new AnnotatedDesktopCapture( WithInk( ), new( new( 100, 80 ) ) { Zoom = 2, Frozen = new( frozen, verified ) }, Output,
            id => id == frozen && available ? ( ReadOnlyMemory<byte>? ) old : null );

        var result = await new CaptureService( TimeProvider.System, direct: direct, drawings: drawings )
            .CaptureAsync( Output, "full", TestContext.Current.CancellationToken );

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

        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 ), true, null ) );
        var drawings = new AnnotatedDesktopCapture( WithInk( ), new( new( 100, 80 ) ), Output, _ => null, lifecycle: lifecycle );

        var work = new CaptureService( TimeProvider.System, direct: direct, drawings: drawings )
            .CaptureAsync( Output, "full", TestContext.Current.CancellationToken );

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
        var drawings = new AnnotatedDesktopCapture( WithInk( ), view, Output, id => id == frozen ? ( ReadOnlyMemory<byte>? ) png : null );

        var result = await new CaptureService( TimeProvider.System, direct: direct, drawings: drawings )
            .CaptureAsync( Output, "full", TestContext.Current.CancellationToken );

        using var image = SKBitmap.Decode( CapturePixels.Png( result.Pixels!.Value ) );
        Assert.True( result.Success );
        Assert.Equal( SKColors.Red, image.GetPixel( 60, 60 ) );
        Assert.Equal( retained ? SKColors.Lime : SKColors.Blue, image.GetPixel( 10, 10 ) );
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
        var drawings = new AnnotatedDesktopCapture( WithInk( left: 120 ), new( new( 100, 80 ) ), Output, _ => null, others: [view] );

        var result = await new CaptureService( TimeProvider.System, direct: direct, drawings: drawings )
            .CaptureAsync( Output, "monitors", TestContext.Current.CancellationToken, [right] );

        using var image = SKBitmap.Decode( CapturePixels.Png( result.Pixels!.Value ) );
        Assert.Equal( (400, 160), (image.Width, image.Height) );
        Assert.Equal( SKColors.Red, image.GetPixel( 260, 60 ) );
        Assert.Equal( SKColors.Lime, image.GetPixel( 360, 60 ) );
        Assert.Equal( SKColors.Blue, image.GetPixel( 60, 60 ) );
        Assert.Equal( new string?[] { null, "RIGHT" }, direct.Requested );
    }

    /// <summary>
    /// The overlay is hidden until every monitor is read, so nothing is drawn before that: the two halves of the picture are taken right after
    /// each other, and the overlay does not wait for a drawing. The page has a picture, which each drawing asks for.
    /// </summary>
    [Fact]
    public async Task EveryMonitorIsReadBeforeTheOverlayReturnsAndAnythingIsDrawn( )
    {
        var right = new CaptureGeometry( "RIGHT", 200, 200, 100, 80, 200, 160 );
        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 ), true, null, Output: Output ) );
        direct.Outputs["RIGHT"] = new( FakeDesktopCapture.Solid( 200, 160, 0, 255, 0 ), true, null, Output: right );
        var steps = new List<(string Step, int Reads)>( );
        var lifecycle = new AcquisitionLifecycle( _ =>
        {
            steps.Add( (Restored, direct.Calls) );

            return Task.CompletedTask;
        }, _ => throw new InvalidOperationException( "No portal" ) );

        var png = CapturePixels.Png( FakeDesktopCapture.Solid( 20, 20, 0, 0, 255 ) );
        var view = new MonitorView( "RIGHT", new( new( 100, 80 ) ) { SurfaceOffset = new( 100, 0 ) }, null );
        var drawings = new AnnotatedDesktopCapture( WithPicture( ), new( new( 100, 80 ) ), Output, _ =>
        {
            steps.Add( (Drawn, direct.Calls) );

            return png;
        }, lifecycle: lifecycle, others: [view] );

        var result = await new CaptureService( TimeProvider.System, direct: direct, drawings: drawings )
            .CaptureAsync( Output, "monitors", TestContext.Current.CancellationToken, [right] );

        Assert.True( result.Success );
        Assert.Equal( (Restored, 2), steps[0] );
        Assert.NotEmpty( steps.Skip( 1 ) );
        Assert.All( steps.Skip( 1 ), step => Assert.Equal( (Drawn, 2), step ) );
    }

    /// <summary>A session whose active page has a picture that reaches over both monitors.</summary>
    private static Session WithPicture( )
    {
        var session = WithInk( );
        var picture = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = new( new string( 'e', 64 ) ),
            Placement = new( new( 80, 20 ), 0 ),
            Size = new( 40, 20 ),
            Style = session.Tools.StyleFor( Tool.Image )
        };

        var scenes = session.Document.Scenes.Select( scene => scene.Id == session.Document.ActiveScene ? scene with { Shapes = [picture] } : scene );

        return session with { Document = session.Document with { Scenes = [.. scenes] } };
    }

    /// <summary>Another monitor that shows its frozen tile cannot be drawn over its live read, which no longer matches what it shows.</summary>
    [Fact]
    public void AMonitorShowingItsFrozenTileIsNotDrawnOverItsLiveRead( )
    {
        var right = new CaptureGeometry( "RIGHT", 200, 200, 100, 80, 200, 160 );
        var live = new DirectCaptureResult( FakeDesktopCapture.Solid( 200, 160, 0, 255, 0 ), true, null, Output: right );
        var tile = new FrozenBackground( new( new string( 'b', 64 ) ), true );
        var view = new MonitorView( "RIGHT", new( new( 100, 80 ) ) { SurfaceOffset = new( 100, 0 ), Frozen = tile }, null );
        var drawings = new AnnotatedDesktopCapture( WithInk( left: 120 ), new( new( 100, 80 ) ), Output, _ => null, others: [view] );

        var read = drawings.Draw( live, right, TestContext.Current.CancellationToken );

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
        var drawings = new AnnotatedDesktopCapture( WithInk( ), new( new( 100, 80 ) ), Output, _ => null );
        var result = await CaptureService.DirectAsync( direct, Output, [other], new Rect2( 80, 210, 150, 250 ), TestContext.Current.CancellationToken,
            drawings );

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
        var drawings = new AnnotatedDesktopCapture( WithInk( ), new( new( 100, 80 ) ), Output, _ => throw new InvalidOperationException( "Must not render" ) );
        var capture = new CaptureService( TimeProvider.System, direct: new FakeDesktopCapture( read ), drawings: drawings );

        Assert.Same( read, drawings.Draw( read, Output, TestContext.Current.CancellationToken ) );
        Assert.Null( (await capture.CaptureAsync( Output, "full", TestContext.Current.CancellationToken )).Pixels );
        await Assert.ThrowsAsync<OperationCanceledException>( ( ) => capture.CaptureAsync( Output, "full", new CancellationToken( true ) ) );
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

        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 ), true, null ) );
        var drawings = new AnnotatedDesktopCapture( session, new( new( 100, 80 ) ), Output, _ => null );

        var result = await new CaptureService( TimeProvider.System, direct: direct, drawings: drawings )
            .CaptureAsync( Output, "full", TestContext.Current.CancellationToken );

        using var image = SKBitmap.Decode( CapturePixels.Png( result.Pixels!.Value ) );
        Assert.Equal( new SKColor( alpha, alpha, 255 ), image.GetPixel( 10, 10 ) );
        Assert.Equal( SKColors.Red, image.GetPixel( 60, 60 ) );
    }
}
