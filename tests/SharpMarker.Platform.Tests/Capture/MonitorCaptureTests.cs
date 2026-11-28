using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// A capture across two monitors: the toolbar's monitor and the other one each show a transparent frame, the capture starts once both are
/// shown, and both restore once it completes. Another monitor that never shows its transparent frame cancels the capture after the wait.
/// </summary>
[Collection( "Native environment" )]
public sealed class MonitorCaptureTests
{
    private static readonly TimeSpan MonitorWait = TimeSpan.FromMilliseconds( 500 );

    /// <summary>The other monitor's frame callback only says its frame will be drawn, so a presented toolbar frame starts as a callback would.</summary>
    [Fact]
    public void ACaptureAcrossMonitorsStartsOnceEveryMonitorShowsItsTransparentFrameAndBothRestore( )
    {
        using var fixture = TwoMonitors( );
        var starts = new List<CaptureBarrier>( );
        var cleared = Count( fixture, "opaque null" );
        var covered = Count( fixture, "opaque full" );

        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), starts.Add ) );
        fixture.Pump( );

        Assert.Equal( [CaptureBarrier.FrameCallback], starts );
        Assert.Equal( cleared + 2, Count( fixture, "opaque null" ) );
        fixture.Runtime.CompleteCapture( new( 1 ) );
        fixture.Pump( );
        Assert.Equal( covered + 2, Count( fixture, "opaque full" ) );
        Assert.Null( fixture.Server.Failure );
    }

    [Fact]
    public void AnotherMonitorThatNeverShowsItsTransparentFrameCancelsTheCaptureAfterTheWait( )
    {
        using var fixture = TwoMonitors( );
        fixture.Server.SendFrameCallbacks = false;
        var starts = new List<CaptureBarrier>( );
        var covered = Count( fixture, "opaque full" );

        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), starts.Add ) );
        fixture.Pump( );
        Assert.Empty( starts );
        fixture.Clock.Advance( MonitorWait );
        fixture.Pump( );

        Assert.Equal( [CaptureBarrier.Canceled], starts );
        Assert.False( fixture.Runtime.SuppressForCapture( new( 2 ), starts.Add ) );
        fixture.Runtime.CompleteCapture( new( 1 ) );
        fixture.Pump( );
        Assert.Equal( covered + 2, Count( fixture, "opaque full" ) );
        Assert.Equal( [CaptureBarrier.Canceled], starts );
    }

    [Fact]
    public void ACaptureCanceledWhileItWaitsForTheOtherMonitorIsToldAtOnce( )
    {
        using var fixture = TwoMonitors( );
        fixture.Server.SendFrameCallbacks = false;
        var starts = new List<CaptureBarrier>( );

        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), starts.Add ) );
        fixture.Pump( );
        Assert.Empty( starts );
        fixture.Runtime.CancelCapture( new( 1 ) );

        Assert.Equal( [CaptureBarrier.Canceled], starts );
        fixture.Clock.Advance( MonitorWait );
        fixture.Pump( );
        Assert.Equal( [CaptureBarrier.Canceled], starts );
    }

    /// <summary>
    /// The other monitor's restoring frame is not always committed at once: every buffer may still be held, or its paint may fail. Until it
    /// is, that monitor still shows its transparent frame, and a capture that begins meanwhile counts it as shown instead of waiting for a
    /// second transparent frame that monitor will not commit.
    /// </summary>
    [Fact]
    public void ACaptureThatBeginsBeforeTheOtherMonitorRestoresStartsOverItsTransparentFrame( )
    {
        using var fixture = TwoMonitors( );
        var painting = new PaintingSurface( );
        fixture.Controller.State.Surfaces.Push( painting );
        var starts = new List<CaptureBarrier>( );
        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), starts.Add ) );
        fixture.Pump( );

        painting.Fails = true;
        fixture.Runtime.CompleteCapture( new( 1 ) );
        fixture.Runtime.Step( fixture.Queue, _ => { }, TimeSpan.Zero );
        painting.Fails = false;

        Assert.True( fixture.Runtime.SuppressForCapture( new( 2 ), starts.Add ) );
        fixture.Pump( );
        fixture.Clock.Advance( MonitorWait );
        fixture.Pump( );

        Assert.Equal( [CaptureBarrier.FrameCallback, CaptureBarrier.FrameCallback], starts );
        AssertBothMonitorsRestore( fixture, new( 2 ) );
    }

    /// <summary>
    /// The application gives the overlay back from its dialog and completes the capture in one owner turn, and the other monitor shows
    /// nothing until its remap is configured and painted. A capture that begins meanwhile finds that monitor showing nothing, and is not
    /// canceled as if it still showed the overlay.
    /// </summary>
    [Fact]
    public void ACaptureThatBeginsRightAfterADialogStartsWhileTheOtherMonitorShowsNothing( )
    {
        using var fixture = TwoMonitors( );
        var starts = new List<CaptureBarrier>( );
        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), starts.Add ) );
        fixture.Pump( );
        fixture.Runtime.UnmapForDialog( );
        fixture.Pump( );

        fixture.Queue.Post( 1 );
        fixture.Runtime.Step( fixture.Queue, _ =>
        {
            fixture.Runtime.RemapAfterDialog( );
            fixture.Runtime.CompleteCapture( new( 1 ) );
        }, TimeSpan.Zero );

        Assert.True( fixture.Runtime.SuppressForCapture( new( 2 ), starts.Add ) );
        fixture.Pump( );
        fixture.Clock.Advance( MonitorWait );
        fixture.Pump( );

        Assert.Equal( [CaptureBarrier.FrameCallback, CaptureBarrier.FrameCallback], starts );
        AssertBothMonitorsRestore( fixture, new( 2 ) );
    }

    /// <summary>
    /// A capture can end while the other monitor's transparent frame still waits for its callback, as when that monitor did not confirm it
    /// in time. Its restoring frame lets go of that callback, and may not be committed at once. A capture that begins then commits a new
    /// transparent frame there, whose callback can come, instead of waiting for the one that was let go of and being canceled.
    /// </summary>
    [Fact]
    public void ACaptureAfterAnUnconfirmedTransparentFrameCommitsANewOneOnTheOtherMonitor( )
    {
        using var fixture = TwoMonitors( );
        var painting = new PaintingSurface( );
        fixture.Controller.State.Surfaces.Push( painting );
        fixture.Server.SendFrameCallbacks = false;
        var starts = new List<CaptureBarrier>( );
        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), starts.Add ) );
        fixture.Pump( );

        painting.Fails = true;
        fixture.Clock.Advance( MonitorWait );
        fixture.Runtime.Step( fixture.Queue, _ => { }, TimeSpan.Zero );
        painting.Fails = false;

        fixture.Runtime.CompleteCapture( new( 1 ) );
        Assert.True( fixture.Runtime.SuppressForCapture( new( 2 ), starts.Add ) );
        fixture.Server.SendFrameCallbacks = true;
        fixture.Pump( );
        fixture.Clock.Advance( MonitorWait );
        fixture.Pump( );

        Assert.Equal( [CaptureBarrier.Canceled, CaptureBarrier.FrameCallback], starts );
        AssertBothMonitorsRestore( fixture, new( 2 ) );
    }

    private static void AssertBothMonitorsRestore( RuntimeFixture fixture, OperationId operation )
    {
        var covered = Count( fixture, "opaque full" );
        fixture.Runtime.CompleteCapture( operation );
        fixture.Pump( );

        Assert.Equal( covered + 2, Count( fixture, "opaque full" ) );
        Assert.Null( fixture.Server.Failure );
    }

    private static RuntimeFixture TwoMonitors( ) => new( presentation: FakePresentation.Presented, outputs:
    [
        new( 120, "wl_output", 4, new( "A", 400, 240, 0, 0, 400, 240 ) ),
        new( 121, "wl_output", 4, new( "B", 400, 240, 400, 0, 400, 240 ) ),
        new( 122, "zxdg_output_manager_v1", 3 )
    ], outputName: "A", arrange: monitors => new( [.. monitors.Select( monitor => new MonitorTaking( monitor.Id, monitor.Name! ) )] ) );

    private static int Count( RuntimeFixture fixture, string request ) => fixture.Server.Requests.Count( recorded => recorded == request );

    /// <summary>Paints nothing, or fails to paint while <see cref="Fails"/> is set, so a frame that shows the overlay is not committed.</summary>
    private sealed class PaintingSurface : ISurface
    {
        internal bool Fails;

        public SurfaceId Id => new( "failing-paint" );

        public SurfaceTraits Traits => SurfaceTraits.None;

        public bool WantsKeys => false;

        public bool Contains( Point2 point ) => false;

        public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.None;

        public long? NextDeadline( long now ) => null;

        public Outcome Handle( InputEvent input ) => Outcome.Ignored;

        public void Build( DisplayListBuilder builder, LayoutContext layout )
        {
            if ( Fails )
            {
                throw new IOException( "paint proof" );
            }
        }
    }
}
