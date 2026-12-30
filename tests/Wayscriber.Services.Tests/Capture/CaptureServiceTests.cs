using System.Text.Json;
using Wayscriber.Domain;
using Wayscriber.Services.Capture;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class CaptureServiceTests
{
    private static CaptureGeometry Output => new( "TEST", -100, 20, 2304, 1296, 3840,
        2160 );

    /// <summary>Pixels whose blue and green bytes hold their own column and row, modulo 256, so a crop can be located.</summary>
    private static RasterPixels Gradient( int width, int height )
    {
        var bytes = new byte[width * height * 4];
        for ( var y = 0; y < height; y++ )
        {
            for ( var x = 0; x < width; x++ )
            {
                var at = (y * width + x) * 4;
                (bytes[at], bytes[at + 1], bytes[at + 2], bytes[at + 3]) = (( byte ) x, ( byte ) y, ( byte ) (x >> 8 | y >> 8 << 4), 255);
            }
        }

        return new( width, height, bytes );
    }

    private static (int B, int G, int R, int A) Bgra( RasterPixels pixels, int x, int y )
    {
        var at = (y * pixels.Width + x) * 4;
        var bytes = pixels.Bgra.Span;

        return (bytes[at], bytes[at + 1], bytes[at + 2], bytes[at + 3]);
    }

    /// <summary>The source column and row a cropped pixel came from.</summary>
    private static (int X, int Y) At( RasterPixels pixels, int x, int y )
    {
        var at = (y * pixels.Width + x) * 4;
        var bytes = pixels.Bgra.Span;

        return (bytes[at] | (bytes[at + 2] & 0xF) << 8, bytes[at + 1] | bytes[at + 2] >> 4 << 8);
    }

    /// <summary>A full screenshot takes verified direct pixels as they are.</summary>
    [Fact]
    public async Task AFullScreenshotUsesVerifiedDirectPixels( )
    {
        var pixels = Gradient( 3840, 2160 );
        var direct = new FakeDesktopCapture( new( pixels, true, null ) );

        var result = await new CaptureService( TimeProvider.System, direct: direct )
            .CaptureAsync( Output, "full", TestContext.Current.CancellationToken );

        Assert.True( result.Success );
        Assert.Equal( pixels, result.Pixels );
        Assert.Equal( [null], direct.Requested );
    }

    /// <summary>
    /// A window inside the output is cut from the direct read: its logical coordinates relative to the output, scaled to native pixels by 5/3,
    /// edges rounded outwards.
    /// </summary>
    [Fact]
    public async Task AWindowInsideTheOutputIsCutFromTheDirectRead( )
    {
        var direct = new FakeDesktopCapture( new( Gradient( 3840, 2160 ), true, null ) );

        var result = await CaptureService.DirectAsync( direct, Output, [], new( -20, 40, 80, 100 ), TestContext.Current.CancellationToken );

        var pixels = Assert.NotNull( result?.Pixels );
        Assert.Equal( new Rect2( -20, 40, 80, 100 ), result.Region );
        Assert.Equal( (167, 101), (pixels.Width, pixels.Height) );
        Assert.Equal( (133, 33), At( pixels, 0, 0 ) );
        Assert.Equal( (299, 133), At( pixels, 166, 100 ) );
    }

    /// <summary>
    /// A window reaching into another output reads this output first, while the overlay is hidden, then the other, and stitches them at this
    /// output's scale: the other output, at scale 1, is resampled up to 5/3.
    /// </summary>
    [Fact]
    public async Task AWindowAcrossOutputsIsStitchedAtThisOutputsScale( )
    {
        var left = new CaptureGeometry( "LEFT", -1380, 20, 1280, 720, 1280,
            720 );

        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 3840, 2160, 255, 0, 0 ), true, null ) );
        direct.Outputs["LEFT"] = new( FakeDesktopCapture.Solid( 1280, 720, 0, 0, 255 ), true, null );

        var result = await CaptureService.DirectAsync( direct, Output, [left], new( -150, 40, -50, 100 ), TestContext.Current.CancellationToken );

        var pixels = Assert.NotNull( result?.Pixels );
        Assert.Equal( [null, "LEFT"], direct.Requested );
        Assert.Equal( (167, 100), (pixels.Width, pixels.Height) );
        Assert.Equal( (0, 0, 255, 255), Bgra( pixels, 10, 50 ) );
        Assert.Equal( (255, 0, 0, 255), Bgra( pixels, 150, 50 ) );
    }

    /// <summary>
    /// The window was mapped onto the outputs as they were when it was located. A read of an output that moved or changed scale since then is
    /// verified for its new geometry, so its pixels would land in the wrong place: the capture is refused.
    /// </summary>
    [Theory]
    [InlineData( "TEST" )]
    [InlineData( "LEFT" )]
    public async Task AWindowIsRefusedWhenAnOutputChangedMeanwhile( string changed )
    {
        var left = new CaptureGeometry( "LEFT", -1380, 20, 1280, 720, 1280,
            720 );

        // Each output as it was when read: TEST at scale 2 instead of 5/3, or LEFT moved 100 to the right.
        var readTest = changed == "TEST"
            ? new CaptureGeometry( "TEST", -100, 20, 1920, 1080, 3840,
                2160 )
            : Output;

        var readLeft = changed == "LEFT"
            ? new CaptureGeometry( "LEFT", -1280, 20, 1280, 720, 1280,
                720 )
            : left;

        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 3840, 2160, 255, 0, 0 ), true, null, Output: readTest ) );
        direct.Outputs["LEFT"] = new( FakeDesktopCapture.Solid( 1280, 720, 0, 0, 255 ), true, null, Output: readLeft );

        Assert.Null( await CaptureService.DirectAsync( direct, Output, [left], new( -150, 40, -50, 100 ), TestContext.Current.CancellationToken ) );
    }

    /// <summary>
    /// Every source stays in memory until the stitch is drawn, so a window whose sources and result would exceed 1 GiB is refused before any
    /// other output is read.
    /// </summary>
    [Fact]
    public async Task AStitchOverAGibibyteIsRefusedBeforeReadingOtherOutputs( )
    {
        var huge = new CaptureGeometry( "LEFT", -1380, 20, 1280, 720, 16384,
            16384 );

        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 3840, 2160, 255, 0, 0 ), true, null ) );

        Assert.Null( await CaptureService.DirectAsync( direct, Output, [huge], new( -150, 40, -50, 100 ), TestContext.Current.CancellationToken ) );
        Assert.Equal( [null], direct.Requested );
    }

    /// <summary>
    /// The stitched result is copied out of its bitmap, so for a moment it is held twice. A strip across seventeen outputs of 4096x2048 holds
    /// 570 MB of sources and a 263 MB result: under 1 GiB with one copy of a source, over it with the second copy of the result.
    /// </summary>
    [Fact]
    public async Task AStitchCountsTheResultTwice( )
    {
        var own = new CaptureGeometry( "TEST", 0, 0, 100, 100, 100,
            100 );

        var others = Enumerable
            .Range( 0, 17 )
            .Select( index => new CaptureGeometry( "OTHER-" + index, 100 + index * 4096, 0, 4096, 2048, 4096,
                2048 ) )
            .ToArray( );

        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 100, 100, 255, 0, 0 ), true, null ) );

        Assert.Null( await CaptureService.DirectAsync( direct, own, others, new( 50, 0, 65686, 1000 ), TestContext.Current.CancellationToken ) );
        Assert.Equal( [null], direct.Requested );
    }

    /// <summary>
    /// The capture keeps the shared memory of its last read for the next one, as large as a source. Four 7680x4320 outputs and a 240 MB
    /// strip fit in 1 GiB with the sources, the result and its copy, but not with that memory too.
    /// </summary>
    [Fact]
    public async Task AStitchCountsTheSharedMemoryTheCaptureKeeps( )
    {
        var own = new CaptureGeometry( "TEST", 0, 0, 100, 100, 100,
            100 );

        var others = Enumerable
            .Range( 0, 4 )
            .Select( index => new CaptureGeometry( "OTHER-" + index, 100 + index * 7680, 0, 7680, 4320, 7680,
                4320 ) )
            .ToArray( );

        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 100, 100, 255, 0, 0 ), true, null ) );

        Assert.Null( await CaptureService.DirectAsync( direct, own, others, new( 50, 0, 23150, 2597 ), TestContext.Current.CancellationToken ) );
        Assert.Equal( [null], direct.Requested );
    }

    /// <summary>With no direct capture offered, nothing is read.</summary>
    [Fact]
    public async Task WithoutDirectCaptureNothingIsRead( )
    {
        var direct = new FakeDesktopCapture( new( null, false, new DiagnosticWorkerNotice( "No protocol" ), true ) ) { Available = false };

        var result = await new CaptureService( TimeProvider.System, direct: direct )
            .CaptureAsync( Output, "full", TestContext.Current.CancellationToken );

        Assert.False( result.Success );
        Assert.Equal( 0, direct.Calls );
    }

    /// <summary>
    /// A region is picked in the overlay and cropped from its frozen frame; one that reaches the service is for the portal to choose, so
    /// nothing is read and no helper asks anyone to select.
    /// </summary>
    [Fact]
    public async Task ARegionIsLeftToThePortal( )
    {
        var direct = new FakeDesktopCapture( new( Gradient( 3840, 2160 ), true, null ) );

        var result = await new CaptureService( TimeProvider.System, direct: direct )
            .CaptureAsync( Output, "region", TestContext.Current.CancellationToken );

        Assert.False( result.Success );
        Assert.False( result.Canceled );
        Assert.Equal( 0, direct.Calls );
    }

    /// <summary>An unverified direct read is not exact enough to save or cut from, so the screenshot is refused.</summary>
    [Fact]
    public async Task UnverifiedReadsAreRefused( )
    {
        var direct = new FakeDesktopCapture( new( Gradient( 3840, 2160 ), false, null ) );

        var result = await new CaptureService( TimeProvider.System, direct: direct )
            .CaptureAsync( Output, "full", TestContext.Current.CancellationToken );

        Assert.False( result.Success );
        Assert.Null( result.Pixels );
        Assert.Equal( "The screen could not be captured exactly", result.Failure?.Format( UiText.English ) );
        Assert.Null( await CaptureService.DirectAsync( direct, Output, [], new( -20, 40, 80, 100 ), TestContext.Current.CancellationToken ) );
    }

    [Fact]
    public void HyprlandWindowGeometryIsLogicalEvenWhenItsOutputUsesFractionalScaling( )
    {
        using var window = JsonDocument.Parse( "{\"at\":[100,200],\"size\":[300,150],\"monitor\":1}" );
        Assert.Equal( new Rect2( 100, 200, 400, 350 ), CaptureService.HyprlandRectangle( window.RootElement ) );
    }

    [Theory]
    [InlineData( true, """{"at":[100,200],"size":[300,150],"class":"editor","title":"Notes"}""" )]
    [InlineData( false, """
        {"nodes":[{"focused":true,"rect":{"x":100,"y":200,"width":300,"height":150},"app_id":"editor","name":"Notes"}]}
        """ )]
    public void AWindowCaptureKeepsTheCompositorsSourceNames( bool hyprland, string json )
    {
        using var window = JsonDocument.Parse( json );

        var capture = CaptureService.ReadWindow( window.RootElement, hyprland );

        Assert.NotNull( capture );
        Assert.Equal( new Rect2( 100, 200, 400, 350 ), capture.Bounds );
        Assert.Equal( "editor", capture.App );
        Assert.Equal( "Notes", capture.Title );
    }

    [Fact]
    public void CompositorBoundsDoNotOverflowWhenPositionAndExtentExceedAnInteger( )
    {
        using var hyprland = JsonDocument.Parse( "{\"at\":[2147483647,2147483647],\"size\":[1024,1024]}" );
        using var sway = JsonDocument.Parse( "{\"rect\":{\"x\":2147483647,\"y\":2147483647,\"width\":1024,\"height\":1024}}" );
        var expected = new Rect2( int.MaxValue, int.MaxValue, 2147484671L, 2147484671L );

        Assert.Equal( expected, CaptureService.HyprlandRectangle( hyprland.RootElement ) );
        Assert.Equal( expected, WindowGeometry.Sway( sway.RootElement ) );
    }

    [Theory]
    [InlineData( "[]" )]
    [InlineData( "{\"at\":[\"bad\",200],\"size\":[300,150]}" )]
    [InlineData( "{\"at\":[100,200],\"size\":[300,null]}" )]
    [InlineData( "{\"at\":[100,200],\"size\":[0,150]}" )]
    [InlineData( "{\"at\":[100,200],\"size\":[-1,150]}" )]
    [InlineData( "{\"at\":[100,200],\"size\":[8193,8192]}" )]
    public void MalformedWindowMetadataIsARefusal( string json )
    {
        using var window = JsonDocument.Parse( json );
        Assert.Null( CaptureService.HyprlandRectangle( window.RootElement ) );
    }
}
