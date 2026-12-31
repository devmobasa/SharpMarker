using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using Wayscriber.App;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Platform.Wayland;
using Wayscriber.Services.Capture;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

public sealed partial class FreezeAcquisitionTests
{
    /// <summary>
    /// The eyedropper reads the screen as composed, the overlay included, so nothing of the overlay hides: the one frame committed before the
    /// read shows it as it was, with only the pointer hidden, where a hidden read commits a transparent one and a restored one; only the
    /// picked notice repaints afterwards. The portal is off, so the picked colour can only have come from the direct read; the fake writes
    /// no pixels, so it is black.
    /// </summary>
    [Fact]
    public void TheEyedropperReadsTheComposedScreenWithoutHidingTheOverlay( )
    {
        using var fixture = new FreezeFixture( new( ) { AllowPortalFallback = false }, direct: true );
        fixture.Controller.Execute( CommandNames.PickScreenColor );
        var commits = fixture.Requests.Count( request => request == "wl_surface.commit" );
        var now = TimeProvider.System.GetTimestamp( );

        var sample = Assert.Single( fixture
            .Controller.Handle( new PointerButton( now, new( 400, 300 ), MouseButton.Left, true, Modifiers.None ) )
            .Effects.OfType<SampleScreen>( ) );

        fixture.Sample( sample );
        fixture.PumpUntil( ( ) => fixture.Requests.Contains( "ext.capture" ) );
        Assert.NotNull( fixture.Overlay.ShownPixel( FreezeFixture.Probe ) );
        fixture.PumpUntil( ( ) => !fixture.Controller.State.Operations.IsBusy( OperationSlot.ColorSample ) );

        Assert.Equal( "Picked #000000", fixture.Controller.State.Notices.Text );
        var requests = fixture.Requests.ToList( );
        var read = requests.IndexOf( "ext.capture" );
        Assert.True( read >= 0, "The colour must come from a direct read." );
        Assert.Equal( commits + 1, requests
            .Take( read )
            .Count( request => request == "wl_surface.commit" ) );

        Assert.Equal( commits + 2, requests.Count( request => request == "wl_surface.commit" ) );
    }

    /// <summary>
    /// Opening frozen, the explicit freeze starts before the overlay paints: the overlay maps with the transparent capture frame, and the
    /// first frame it shows is already the frozen desktop, read once and verified. The fake writes no pixels, so the frozen desktop is
    /// opaque black where a live frame is clear. The freeze is held as an explicit one: zooming in and back to 100% keeps it.
    /// </summary>
    [Fact]
    public void OpeningFrozenShowsTheFrozenDesktopInTheFirstFrame( )
    {
        using var fixture = new FreezeFixture( new( ) { AllowPortalFallback = false }, direct: true, openFrozen: true );

        Assert.Equal( new Rgba( 0, 0, 0 ), fixture.FirstShown );
        Assert.False( fixture.MarkedBeforeShown );
        var frozen = fixture.Controller.State.Viewport.Frozen;
        Assert.True( frozen?.Verified );
        Assert.Equal( 1, fixture.Controller.State.Viewport.Zoom );
        fixture.Controller.Execute( CommandNames.ZoomIn );
        fixture.Controller.SettleView( );
        Assert.True( fixture.Controller.State.Viewport.Zoom > 1 );
        fixture.Controller.Execute( CommandNames.ResetZoom );
        fixture.Controller.SettleView( );
        Assert.Equal( 1, fixture.Controller.State.Viewport.Zoom );
        Assert.Equal( frozen, fixture.Controller.State.Viewport.Frozen );
        Assert.Equal( 1, fixture.Requests.Count( request => request == "ext.capture" ) );
    }

    /// <summary>
    /// Opening frozen, the overlay is resized after its transparent frame, before the freeze it started arrives. That freeze is for the old
    /// viewport, so another starts at the new size while the overlay is still unseen: the first frame shown holds the second. A new scale
    /// takes the same path, as it replaces the buffers and resets the viewport too.
    /// </summary>
    [Fact]
    public void AResizeBeforeTheFreezeArrivesFreezesAgainBeforeShowing( )
    {
        using var fixture = new FreezeFixture( new( ) { AllowPortalFallback = false }, direct: true, openFrozen: true,
            ext: new( FakeCaptureOutcome.Withheld, 800, 600 ), unseen: unseen =>
            {
                unseen.PumpUntil( ( ) => unseen.Requests.Contains( "ext.capture" ) );
                unseen.Server.ConfigureLayer( 640, 480 );
                unseen.Server.Ext = new( Width: 800, Height: 600 );
                unseen.Server.ReleaseCaptures( true );
                unseen.Sync( );
            } );

        Assert.Equal( new Rgba( 0, 0, 0 ), fixture.FirstShown );
        Assert.False( fixture.MarkedBeforeShown );
        Assert.True( fixture.Controller.State.Viewport.Frozen?.Verified );
        Assert.Equal( new Size2( 640, 480 ), fixture.Controller.State.Viewport.Size );
        Assert.Equal( 2, fixture.Requests.Count( request => request == "ext.capture" ) );
    }

    /// <summary>
    /// Opening frozen without frame pacing, the transparent frame is never confirmed and the overlay is resized meanwhile. The unconfirmed
    /// capture ends without reading anything, but holds the suppression until its cancellation is handled, after the frame that the timeout
    /// would otherwise paint at once. The overlay waits for it, unseen, so the freeze started again at the new size is not refused, and the
    /// first frame shown holds that freeze.
    /// </summary>
    [Fact]
    public void AnUnconfirmedFreezeAndAResizeFreezeAgainBeforeShowing( )
    {
        using var fixture = new FreezeFixture( new( ) { AllowPortalFallback = false }, direct: true, openFrozen: true, frameCallbacks: false, unseen: unseen =>
        {
            unseen.PumpUntil( ( ) => unseen.Requests.Contains( "wl_surface.attach buffer" ) );
            unseen.Server.ConfigureLayer( 640, 480 );
            unseen.Server.SendFrameCallbacks = true;
        } );

        Assert.Equal( new Rgba( 0, 0, 0 ), fixture.FirstShown );
        Assert.False( fixture.MarkedBeforeShown );
        Assert.True( fixture.Controller.State.Viewport.Frozen?.Verified );
        Assert.Equal( new Size2( 640, 480 ), fixture.Controller.State.Viewport.Size );
        Assert.Equal( 1, fixture.Requests.Count( request => request == "ext.capture" ) );
    }

    /// <summary>
    /// A daemon started with <c>--mode</c> applies it at its first activation, and applying a mode drops any freeze. Opening frozen that
    /// first time, the mode is applied before the freeze starts, so the overlay still opens frozen and stays frozen.
    /// </summary>
    [Fact]
    public void AStartupModeIsAppliedBeforeTheFirstShowingFreezes( )
    {
        using var fixture = new FreezeFixture( new( ) { AllowPortalFallback = false }, direct: true, openFrozen: true, mode: "transparent" );

        Assert.Equal( new Rgba( 0, 0, 0 ), fixture.FirstShown );
        Assert.False( fixture.MarkedBeforeShown );
        var steps = 0;
        fixture.PumpUntil( ( ) => ++steps > 20 );
        Assert.True( fixture.Controller.State.Viewport.Frozen?.Verified );
        Assert.Equal( 1, fixture.Requests.Count( request => request == "ext.capture" ) );
    }

    /// <summary>
    /// A <c>--toggle --frozen</c> showing that fails to connect leaves no request behind: the daemon's next ordinary showing starts live and
    /// reads nothing.
    /// </summary>
    [Fact]
    public void AFailedFrozenShowingLeavesTheNextShowingLive( )
    {
        using var fixture = new FreezeFixture( new( ) { AllowPortalFallback = false }, direct: true, failedFrozenShow: true );

        Assert.Equal( new Rgba( 0, 0, 0, 0 ), fixture.FirstShown );
        Assert.Null( fixture.Controller.State.Viewport.Frozen );
        Assert.DoesNotContain( "ext.capture", fixture.Requests );
    }

    /// <summary>
    /// A region screenshot picked in the overlay is cropped from the freeze the picker showed: the freeze's read is the only one, and the file
    /// holds exactly the picked region at the output's scale.
    /// </summary>
    [Fact]
    public void ARegionScreenshotIsCroppedFromThePickersFreeze( )
    {
        var shots = Directory.CreateTempSubdirectory( "sm-region-" );
        try
        {
            using var fixture = new FreezeFixture( new( )
            {
                RegionReview = false,
                AllowPortalFallback = false,
                ScreenshotDirectory = shots.FullName,
                CopyToClipboard = false,
                ExitAfterCapture = false
            }, direct: true, wired: true );

            fixture.Controller.DirectCapture = true;

            // The compositor's windows are left out: the test must not ask the session it runs in.
            foreach ( var effect in fixture
                         .Controller.Execute( CommandNames.CaptureSelection )
                         .Effects.Where( effect => effect is not ListWindows ) )
            {
                fixture.Effect( effect );
            }

            fixture.PumpUntil( ( ) => fixture.Controller.State.Viewport.Frozen is not null );
            var reads = fixture.Requests.Count( request => request == "ext.capture" );

            // The drag arrives as the compositor's pointer events, so the runtime hands its effects over in their real order.
            fixture.Server.EnterPointer( 100, 120 );
            fixture.Server.LeftButton( true );
            fixture.Server.MovePointer( 200, 160 );
            fixture.Server.MovePointer( 300, 200 );
            fixture.Server.LeftButton( false );
            fixture.PumpUntil( ( ) => !fixture.Controller.State.Operations.IsBusy( OperationSlot.Capture ) &&
                                      !fixture.Controller.State.Surfaces.Contains( new SurfaceId( TestSurfaceNames.RegionPicker ) ) );

            Assert.True( Directory.GetFiles( shots.FullName )
                             .Length ==
                         1, fixture.Controller.State.Notices.Text );

            using var image = SKBitmap.Decode( Assert.Single( Directory.GetFiles( shots.FullName ) ) );
            Assert.Equal( (200, 80), (image.Width, image.Height) );
            Assert.Equal( (1, reads), (reads, fixture.Requests.Count( request => request == "ext.capture" )) );
            Assert.Null( fixture.Controller.State.Viewport.Frozen );
        }
        finally
        {
            shots.Delete( true );
        }
    }

    /// <summary>
    /// Shutdown lets go of the overlay before disposing it, which ends a pick still reading the screen. That ending is not a failed read:
    /// nothing falls back to an overlay that is gone, and disposal completes.
    /// </summary>
    [Fact]
    public void AnEyedropperStillReadingWhenTheOverlayClosesFallsBackToNothing( )
    {
        using var fixture = new FreezeFixture( new( ) { AllowPortalFallback = false }, direct: true );
        fixture.Server.Ext = new( FakeCaptureOutcome.Withheld, 800, 600 );
        fixture.Controller.Execute( CommandNames.PickScreenColor );
        var now = TimeProvider.System.GetTimestamp( );
        var sample = Assert.Single( fixture
            .Controller.Handle( new PointerButton( now, new( 400, 300 ), MouseButton.Left, true, Modifiers.None ) )
            .Effects.OfType<SampleScreen>( ) );

        fixture.Sample( sample );
        fixture.PumpUntil( ( ) => fixture.Requests.Contains( "ext.capture" ) );

        Assert.Null( Record.Exception( fixture.CloseForShutdown ) );
    }

    /// <summary>
    /// The fake offers no presentation feedback, so only a frame callback confirms the transparent frame, which the compositor may not show
    /// yet: a screenshot waits the settle before it reads, as a freeze does, measured from the transparent commit to the read.
    /// </summary>
    [Theory]
    [InlineData( "freeze" )]
    [InlineData( "screenshot" )]
    public void AReadAfterOnlyAFrameCallbackWaitsTheSettle( string acquisition )
    {
        var shots = Directory.CreateTempSubdirectory( "sm-settle-" );
        try
        {
            using var fixture = new FreezeFixture( new( )
            {
                AllowPortalFallback = false,
                ScreenshotDirectory = shots.FullName,
                CopyToClipboard = false,
                ExitAfterCapture = false
            }, direct: true );

            if ( acquisition == "freeze" )
            {
                fixture.StartCapture( fixture.Request( "freeze" ) );
            }
            else
            {
                fixture.Screenshot( Assert.Single( fixture
                    .Controller.Execute( CommandNames.CaptureFullScreen )
                    .Effects.OfType<CaptureScreen>( ) ) );
            }

            fixture.PumpUntil( ( ) => fixture.Requests.Contains( "ext.capture" ) );
            var requests = fixture.Requests.ToList( );
            var times = fixture.Server.RequestTimes;
            var read = requests.IndexOf( "ext.capture" );
            var hidden = requests
                .Take( read )
                .ToList( )
                .LastIndexOf( "wl_surface.commit" );

            Assert.True( System.Diagnostics.Stopwatch.GetElapsedTime( times[hidden], times[read] ) >=
                         CaptureCoordinator.FallbackSettle - TimeSpan.FromMilliseconds( 2 ) );

            fixture.PumpUntil( ( ) =>
                !fixture.Controller.State.Operations.IsBusy( acquisition == "freeze" ? OperationSlot.ZoomFreeze : OperationSlot.Capture ) );

            Assert.True( acquisition == "freeze"
                ? fixture.Controller.State.Viewport.Frozen?.Verified == true
                : Directory.GetFiles( shots.FullName )
                      .Length ==
                  1, fixture.Controller.State.Notices.Text );
        }
        finally
        {
            shots.Delete( true );
        }
    }

    /// <summary>
    /// Escape while the pick's direct read runs cancels that read: the pick, now retired, never falls back to hiding the overlay, and the
    /// next capture is not held up by it.
    /// </summary>
    [Fact]
    public void EscapeDuringAPickEndsItsReadWithoutAFallback( )
    {
        using var fixture = new FreezeFixture( new( ) { AllowPortalFallback = false }, direct: true );
        fixture.Server.Ext = new( FakeCaptureOutcome.Withheld, 800, 600 );
        fixture.Controller.Execute( CommandNames.PickScreenColor );
        var now = TimeProvider.System.GetTimestamp( );
        var sample = Assert.Single( fixture
            .Controller.Handle( new PointerButton( now, new( 400, 300 ), MouseButton.Left, true, Modifiers.None ) )
            .Effects.OfType<SampleScreen>( ) );

        fixture.Sample( sample );
        fixture.PumpUntil( ( ) => fixture.Requests.Contains( "ext.capture" ) );
        var commits = fixture.Requests.Count( request => request == "wl_surface.commit" );

        foreach ( var effect in fixture.Controller.Handle( new KeyEvent( now, KeyCode.Escape, "", true, false, Modifiers.None ) )
                     .Effects )
        {
            fixture.Effect( effect );
        }

        // Straight away: a read still running would refuse the freeze's own read for the second it may take.
        fixture.Server.Ext = new( Width: 800, Height: 600 );
        fixture.StartCapture( fixture.Request( "freeze" ) );
        fixture.PumpUntil( ( ) => !fixture.Controller.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );
        fixture.PumpUntil( ( ) => !fixture.Controller.State.Operations.IsBusy( OperationSlot.ColorSample ) );
        Assert.Contains( "ext_image_copy_capture_frame_v1.destroy", fixture.Requests );
        Assert.True( fixture.Controller.State.Viewport.Frozen?.Verified == true, fixture.Controller.State.Notices.Text );
        Assert.True( fixture.Requests.Count( request => request == "wl_surface.commit" ) > commits );
    }

    /// <summary>
    /// An explicit freeze and a blur can use only verified pixels, so without direct capture neither asks the portal: its answer would be
    /// thrown away after the person approved it.
    /// </summary>
    [Theory]
    [InlineData( "freeze", "Freeze screen requires a verified capture" )]
    [InlineData( "redaction", "redaction added as Secure" )]
    public async Task VerifiedOnlyFreezesSkipThePortalAndSayWhy( string source, string notice )
    {
        var root = Directory.CreateTempSubdirectory( "sm-freeze-portal-" );
        var originalBus = Environment.GetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS" );
        try
        {
            var file = Path.Combine( root.FullName, "desktop.png" );
            File.WriteAllBytes( file, ScenePngBuilder.Image( 800, 600, PngColor.Rgba, ( _, _ ) => SKColors.Cyan ) );
            using var bus = PrivateBus.Start( );

            // The native owner pumps synchronously; the portal must answer on its own context.
            await using var portal =
                await Task.Run( ( ) => FakePortal.StartAsync( bus.Address, FakeBehavior.RespondBeforeReply( 0, new Uri( file ).AbsoluteUri ) ),
                    TestContext.Current.CancellationToken );

            Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", bus.Address );
            using ( var fixture = new FreezeFixture( new( ) { AllowPortalFallback = true } ) )
            {
                fixture.StartCapture( fixture.Request( source ) );
                fixture.PumpUntil( ( ) => !fixture.Controller.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) &&
                                          !fixture.Controller.State.Operations.IsBusy( OperationSlot.RedactionFreeze ) );

                Assert.False( portal.Call.IsCompleted, "A verified-only freeze must never open the screenshot portal" );
                Assert.Null( fixture.Controller.State.Viewport.Frozen );
                Assert.Contains( notice, fixture.Controller.State.Notices.Text, StringComparison.Ordinal );
                Assert.NotNull( fixture.Overlay.ShownPixel( new( 500, 300 ) ) );
            }

            // Positive control: the private portal works, and the ordinary zoom service still permits its fallback.
            var layout = new PortalCaptureLayout( new( "TEST", 0, 0, 800, 600, 800, 600 ), [], null );
            var zoom = await new ZoomCaptureService( TimeProvider.System, portalLayout: _ => Task.FromResult<PortalCaptureLayout?>( layout ) )
                .CaptureAsync( TestContext.Current.CancellationToken );
            Assert.True( portal.Call.IsCompletedSuccessfully );
            Assert.NotNull( zoom.Pixels );
            Assert.Null( zoom.Png );
            Assert.False( zoom.Verified );
        }
        finally
        {
            Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", originalBus );
            root.Delete( true );
        }
    }
}
