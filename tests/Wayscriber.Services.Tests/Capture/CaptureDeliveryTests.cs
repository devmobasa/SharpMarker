using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Interaction.Operations;
using Wayscriber.Services.Capture;
using Wayscriber.Services.Clipboard;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class CaptureDeliveryTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-capture-delivery-" ).FullName;

    [Theory]
    [InlineData( "clipboard", false, null, true )]
    [InlineData( "clipboard", true, false, false )]
    [InlineData( "file", false, true, true )]
    [InlineData( "file", true, false, false )]
    [InlineData( "both", false, true, true )]
    [InlineData( "both", true, false, false )]
    [Trait( "Category", "Linux" )]
    public async Task LaunchExitOverridesWinOverClipboardAndConfigurationDefaults( string sink, bool configured, bool? requested, bool exits )
    {
        using var copy = new StandInTool( "cat > \"$0.bytes\"\n" );
        var clipboard = new ClipboardService( TimeProvider.System, writer: copy.Path );
        var delivery = new CaptureDeliveryService( NullLogger.Instance, clipboard, new( TimeProvider.System, direct: Red( ) ), exitAfterCapture: requested );

        var result = await delivery.RunAsync( new( "TEST", 0, 0, 1, 1, 1,
                1 ), "full", sink, new( ) { ScreenshotDirectory = _root, AllowPortalFallback = false, ExitAfterCapture = configured }, new( "Board" ),
            TestContext.Current.CancellationToken );

        Assert.True( result.Success, result.Feedback.Format( UiText.English ) );
        Assert.Equal( exits, result.Exit );
        Assert.Equal( sink == "clipboard" ? 0 : 1, Directory.GetFiles( _root )
            .Length );

        Assert.Equal( sink != "file", File.Exists( copy.Path + ".bytes" ) );
    }

    [Theory]
    [InlineData( "both", false, true, true )]
    [InlineData( "both", true, true, true )]
    [InlineData( "file", true, true, false )]
    [InlineData( "clipboard", true, false, true )]
    [Trait( "Category", "Linux" )]
    public async Task ExplicitReviewDestinationsIgnoreTheDefaultClipboardSetting( string sink, bool copyDefault, bool saved, bool copied )
    {
        using var copy = new StandInTool( "cat > \"$0.bytes\"\n" );
        var delivery = new CaptureDeliveryService( NullLogger.Instance, new( TimeProvider.System, writer: copy.Path ) );
        var bytes = CapturePixels.Png( FakeDesktopCapture.Solid( 2, 2, 0, 0, 255 ) )!;
        var result = await delivery.DeliverAsync( bytes, sink, new( ) { ScreenshotDirectory = _root, CopyToClipboard = copyDefault }, new( "Review" ),
            TestContext.Current.CancellationToken );

        Assert.True( result.Success, result.Feedback.Format( UiText.English ) );
        Assert.Equal( saved ? 1 : 0, Directory.GetFiles( _root )
            .Length );

        Assert.Equal( copied, File.Exists( copy.Path + ".bytes" ) );
        if ( copied )
        {
            Assert.Equal( bytes, File.ReadAllBytes( copy.Path + ".bytes" ) );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task BothKeepsTheSavedFileWhenTheFakeClipboardFails( )
    {
        using var copy = new StandInTool( "cat >/dev/null\nexit 2\n" );
        var history = new CaptureRecents( AppPaths.ForProfile( Path.Combine( _root, "profile" ) ) );
        var delivery = new CaptureDeliveryService( NullLogger.Instance, new( TimeProvider.System, writer: copy.Path ), recents: history );
        var bytes = CapturePixels.Png( FakeDesktopCapture.Solid( 2, 2, 0, 0, 255 ) )!;
        var result = await delivery.DeliverAsync( bytes, "both", new( ) { ScreenshotDirectory = _root, CopyToClipboard = false }, new( "Review" ),
            TestContext.Current.CancellationToken );

        Assert.False( result.Success );
        Assert.Contains( "saved file was retained", result.Feedback.Format( UiText.English ), StringComparison.Ordinal );
        Assert.Null( Assert.IsType<CaptureDeliveredNotice>( result.Feedback ).ClipboardFailure );
        var saved = Assert.Single( Directory.GetFiles( _root ) );
        Assert.Equal( bytes, File.ReadAllBytes( saved ) );
        Assert.False( result.Exit );
        Assert.Equal( saved, result.SavedPath );
        Assert.Equal( saved, Assert.Single( history.Read( ) ).Path );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Linux" )]
    public async Task FileFailureStillCopiesAndWithholdsSavedActionsEvenWhenTheFileWasPublished( bool published )
    {
        using var copy = new StandInTool( "cat > \"$0.bytes\"\n" );
        var files = FileOperations.Durable with { FlushDirectory = _ => throw new IOException( "Flush failed" ) };
        if ( !published )
        {
            files = files with { WriteNewFile = ( _, _ ) => throw new IOException( "Disk full" ) };
        }

        var delivery = new CaptureDeliveryService( NullLogger.Instance, new( TimeProvider.System, writer: copy.Path ), files: new( files ) );
        byte[] bytes = [1, 2];
        var result = await delivery.DeliverAsync( bytes, "both", new( ) { ScreenshotDirectory = _root, ExitAfterCapture = true }, new( "Board" ),
            TestContext.Current.CancellationToken );

        Assert.False( result.Success );
        Assert.False( result.Exit );
        Assert.Null( result.SavedPath );
        Assert.Equal( bytes, File.ReadAllBytes( copy.Path + ".bytes" ) );
        var notice = Assert.IsType<CaptureDeliveredNotice>( result.Feedback );
        Assert.True( notice.ClipboardRequested );
        Assert.True( notice.Copied );
        if ( published )
        {
            Assert.Equal( new ScreenshotDurabilityUnconfirmedNotice( "Flush failed" ), notice.File );
            Assert.Equal( bytes, File.ReadAllBytes( Assert.Single( Directory.GetFiles( _root ) ) ) );
        }
        else
        {
            Assert.Equal( new ScreenshotSaveFailedNotice( "Disk full" ), notice.File );
            Assert.Empty( Directory.GetFiles( _root ) );
        }
    }

    [Theory]
    [InlineData( "full" )]
    [InlineData( "region" )]
    public async Task PortalFallbackDeliversDirectlyAfterInteractiveSuppressionEvenWithReviewDefault( string area )
    {
        var png = Path.Combine( _root, "portal.png" );
        File.WriteAllBytes( png, ScenePngBuilder.Image( 1, 1, PngColor.Rgba, ( _, _ ) => SKColors.Red ) );
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, new( FakeMode.RespondBeforeReply, 0, new Uri( png ).AbsoluteUri ) );
        var interactive = 0;
        var acquired = 0;
        var lifecycle = new AcquisitionLifecycle( _ =>
        {
            Assert.Equal( 1, interactive );
            acquired++;

            return Task.CompletedTask;
        }, _ =>
        {
            Assert.False( portal.Call.IsCompleted );
            interactive++;

            return Task.CompletedTask;
        } );

        var delivery = new CaptureDeliveryService( NullLogger.Instance, new( TimeProvider.System ), portal: new( NullLogger.Instance, bus.Address ) );
        var result = await delivery.RunAsync( new( "TEST", 0, 0, 1, 1, 1,
                1 ), area, "file", new( ) { AllowPortalFallback = true, ScreenshotDirectory = _root }, new( "Scene" ), TestContext.Current.CancellationToken,
            lifecycle );

        Assert.True( result.Success, result.Feedback.Format( UiText.English ) );
        Assert.Equal( 1, acquired );
        Assert.Equal( area == "region", (await portal.Call).Interactive ); // Portal region selection is independent of Wayscriber's review.
    }

    /// <summary>
    /// A direct read is encoded only after the pixels are acquired, so the overlay is back before compression starts; it is saved in the
    /// configured format at native size.
    /// </summary>
    [Fact]
    public async Task DirectPixelsAreEncodedInTheConfiguredFormatAfterAcquisition( )
    {
        var acquired = 0;
        var lifecycle = new AcquisitionLifecycle( _ =>
        {
            acquired++;
            Assert.Empty( Directory.GetFiles( _root ) );

            return Task.CompletedTask;
        }, _ => throw new InvalidOperationException( "No portal" ) );

        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 64, 32, 0, 0, 255 ), true, null ) );
        var delivery = new CaptureDeliveryService( NullLogger.Instance, new( TimeProvider.System ), new( TimeProvider.System, direct: direct ) );

        var result = await delivery.RunAsync( new( "TEST", 0, 0, 32, 16, 64,
                32 ), "full", "file", new( ) { AllowPortalFallback = false, ScreenshotDirectory = _root, Format = "jpg" }, new( "Scene" ),
            TestContext.Current.CancellationToken, lifecycle );

        Assert.True( result.Success, result.Feedback.Format( UiText.English ) );
        Assert.Equal( 1, acquired );
        using var image = SKBitmap.Decode( File.ReadAllBytes( Assert.Single( Directory.GetFiles( _root ) ) ) );
        Assert.Equal( (64, 32), (image.Width, image.Height) );
        Assert.Equal( [0xFF, 0xD8], File
            .ReadAllBytes( Directory
                .GetFiles( _root )[0] )[..2] );
    }

    [Theory]
    [InlineData( null )]
    [InlineData( true )]
    [InlineData( false )]
    public async Task ClipboardFailureKeepsTheSuccessfulPrivateFileAndReportsPartialSuccess( bool? requested )
    {
        var direct = Red( );
        using var copy = new StandInTool( "cat >/dev/null\nexit 2\n" );
        var clipboard = new ClipboardService( TimeProvider.System, writer: copy.Path );
        var delivery = new CaptureDeliveryService( NullLogger.Instance, clipboard, new( TimeProvider.System, direct: direct ), exitAfterCapture: requested );
        var result = await delivery.RunAsync( new( "TEST", 0, 0, 1, 1, 1,
            1 ), "full", "default", new CaptureConfig
            {
                ScreenshotDirectory = _root,
                FilenameTemplate = "capture",
                ExitAfterCapture = true,
                AllowPortalFallback = false
            }, new( "Board" ), TestContext.Current.CancellationToken );

        Assert.False( result.Success );
        Assert.False( result.Exit );
        Assert.Contains( "Saved", result.Feedback.Format( UiText.English ) );
        Assert.Contains( "clipboard", result.Feedback.Format( UiText.English ), StringComparison.OrdinalIgnoreCase );
        Assert.Single( Directory.GetFiles( _root ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ClipboardOnlySuccessExitsWithoutWritingAFile( )
    {
        var direct = Red( );
        using var copy = new StandInTool( "cat > \"$0.bytes\"\n" );
        var delivery = new CaptureDeliveryService( NullLogger.Instance, new( TimeProvider.System, writer: copy.Path ),
            new( TimeProvider.System, direct: direct ) );

        var result = await delivery.RunAsync( new( "TEST", 0, 0, 1, 1, 1,
            1 ), "full", "clipboard", new CaptureConfig { ScreenshotDirectory = _root }, new( "Board" ), TestContext.Current.CancellationToken );

        Assert.True( result.Success );
        Assert.True( result.Exit );
        Assert.Empty( Directory.GetFiles( _root ) );
        using var image = SKBitmap.Decode( File.ReadAllBytes( copy.Path + ".bytes" ) );
        Assert.Equal( SKColors.Red, image.GetPixel( 0, 0 ) );
    }

    [Fact]
    public async Task PixelAcquisitionRestoresTheOverlayBeforePublishingTheScreenshot( )
    {
        var direct = Red( );
        var acquired = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var restored = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var lifecycle = new AcquisitionLifecycle( async stop =>
        {
            acquired.SetResult( );
            await restored.Task.WaitAsync( stop );
        }, _ => throw new InvalidOperationException( "A full direct capture must keep keyboard ownership" ) );

        var delivery = new CaptureDeliveryService( NullLogger.Instance, new( TimeProvider.System ), new( TimeProvider.System, direct: direct ) );
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        deadline.CancelAfter( TimeSpan.FromSeconds( 5 ) );
        var run = delivery.RunAsync( new( "TEST", 0, 0, 1, 1, 1,
                1 ), "full", "file", new CaptureConfig { ScreenshotDirectory = _root, FilenameTemplate = "capture", AllowPortalFallback = false },
            new( "Board" ),
            deadline.Token, lifecycle );

        try
        {
            Assert.Same( acquired.Task, await Task
                .WhenAny( acquired.Task, run )
                .WaitAsync( deadline.Token ) );

            Assert.Empty( Directory.GetFiles( _root ) );
            Assert.False( run.IsCompleted );
        }
        finally
        {
            restored.TrySetResult( );
        }

        Assert.True( (await run).Success );
        Assert.Single( Directory.GetFiles( _root ) );
    }

    /// <summary>A verified direct read of the one-pixel output, red.</summary>
    private static FakeDesktopCapture Red( ) => new( new( FakeDesktopCapture.Solid( 1, 1, 0, 0, 255 ), true, null ) );

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
