using Wayscriber.Domain;
using Wayscriber.Services.Capture;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed partial class ZoomCaptureTests
{
    [Fact]
    public async Task AStalledDirectReadKeepsItsDeadline( )
    {
        var clock = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        var direct = new StalledDesktopCapture( );
        var work = new ZoomCaptureService( clock, direct: direct ).CaptureAsync( TestContext.Current.CancellationToken, allowPortal: false );
        Assert.Equal( TimeSpan.FromMilliseconds( 1500 ), await direct.Started.Task );
        clock.Advance( TimeSpan.FromSeconds( 2 ) );

        var result = await work.WaitAsync( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken );
        Assert.Null( result.Pixels );
        Assert.Equal( WorkerNoticeId.DesktopBackgroundTimeout, Assert.IsType<FixedWorkerNotice>( result.Failure ).Kind );
    }

    /// <summary>The caller's cancel during the direct read is a cancel, never the background timing out.</summary>
    [Fact]
    public async Task ACallerWhoCancelsDuringTheReadIsNotATimeout( )
    {
        var clock = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        var direct = new StalledDesktopCapture( );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var work = new ZoomCaptureService( clock, direct: direct ).CaptureAsync( stop.Token, allowPortal: false );
        await direct.Started.Task;

        await stop.CancelAsync( );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => work.WaitAsync( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken ) );
    }

    /// <summary>
    /// The owner cancels an acknowledgement it drops, as for an operation it no longer tracks. No budget ran out, so the cancellation goes on
    /// to the worker; it once read as the desktop background timing out, as any cancellation the caller had not asked for did.
    /// </summary>
    [Fact]
    public async Task PixelsWhoseAcknowledgementTheOwnerDroppedAreNotATimeout( )
    {
        var clock = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        var dropped = Task.FromCanceled( new CancellationToken( canceled: true ) );
        var lifecycle = new AcquisitionLifecycle( token =>
        {
            Assert.Equal( TestContext.Current.CancellationToken, token );

            return dropped;
        }, _ => throw new InvalidOperationException( "No portal" ) );

        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 64, 32, 255, 0, 0 ), true, null ) );

        var work = new ZoomCaptureService( clock, direct: direct ).CaptureAsync( TestContext.Current.CancellationToken, lifecycle: lifecycle );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => work.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );
    }

    /// <summary>
    /// The budget bounds the direct reads, which hide the overlay; the owner's acknowledgement of their pixels waits on the caller alone.
    /// Pixels the owner takes after the budget would have ended are still the capture; they once read as the desktop background timing out.
    /// </summary>
    [Fact]
    public async Task PixelsTakenAfterTheBudgetWouldHaveEndedAreStillTheCapture( )
    {
        var held = await HeldPastTheBudgetAsync( );

        held.Acknowledgement.SetResult( );

        var result = await held.Work.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        Assert.Equal( held.Pixels, result.Pixels );
        Assert.Null( result.Failure?.Format( UiText.English ) );
    }

    /// <summary>An acknowledgement the owner drops after the budget would have ended is a cancellation, not the background timing out.</summary>
    [Fact]
    public async Task AnAcknowledgementDroppedAfterTheBudgetWouldHaveEndedIsNotATimeout( )
    {
        var (work, acknowledgement, _) = await HeldPastTheBudgetAsync( );

        acknowledgement.SetCanceled( TestContext.Current.CancellationToken );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => work.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );
    }

    /// <summary>A capture whose pixels the owner has not acknowledged yet when the clock passes the direct budget.</summary>
    private static async Task<HeldAcknowledgement> HeldPastTheBudgetAsync( )
    {
        var clock = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        var asked = new TaskCompletionSource<CancellationToken>( TaskCreationOptions.RunContinuationsAsynchronously );
        var acknowledgement = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var lifecycle = new AcquisitionLifecycle( token =>
        {
            asked.SetResult( token );

            return acknowledgement.Task;
        }, _ => throw new InvalidOperationException( "No portal" ) );

        var pixels = FakeDesktopCapture.Solid( 64, 32, 255, 0, 0 );
        var direct = new FakeDesktopCapture( new( pixels, true, null ) );
        var work = new ZoomCaptureService( clock, direct: direct ).CaptureAsync( TestContext.Current.CancellationToken, lifecycle: lifecycle );
        var waitedOn = await asked.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        Assert.Equal( TestContext.Current.CancellationToken, waitedOn );
        clock.Advance( ZoomCaptureTiming.Default.Total );

        return new( work, acknowledgement, pixels );
    }

    private sealed record HeldAcknowledgement( Task<ZoomCaptureResult> Work, TaskCompletionSource Acknowledgement, RasterPixels Pixels );

    /// <summary>
    /// The direct phase's budget does not cover the portal, which waits for the person: a portal request the owner drops once the budget
    /// would have run out is still a cancellation, not the direct phase timing out.
    /// </summary>
    [Fact]
    public async Task ThePortalPhaseNeverTimesOutOnTheDirectBudget( )
    {
        var clock = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        var asked = new TaskCompletionSource<CancellationToken>( TaskCreationOptions.RunContinuationsAsynchronously );
        var interactive = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var lifecycle = new AcquisitionLifecycle( _ => throw new InvalidOperationException( "No pixels" ), token =>
        {
            asked.SetResult( token );

            return interactive.Task;
        } );

        var direct = new FakeDesktopCapture( new( null, false, new DiagnosticWorkerNotice( "the frame failed" ) ) );
        var work = new ZoomCaptureService( clock, direct: direct ).CaptureAsync( TestContext.Current.CancellationToken, lifecycle: lifecycle );
        var waitedOn = await asked.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        Assert.Equal( TestContext.Current.CancellationToken, waitedOn );
        clock.Advance( ZoomCaptureTiming.Default.Total );

        interactive.SetCanceled( TestContext.Current.CancellationToken );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => work.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );
    }

    private sealed class StalledDesktopCapture : IDesktopCapture
    {
        public bool Available => true;

        internal TaskCompletionSource<TimeSpan> Started { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        public async Task<DirectCaptureResult> CaptureAsync( TimeSpan budget, CancellationToken stop, string? output = null )
        {
            Started.SetResult( budget );
            await Task.Delay( Timeout.InfiniteTimeSpan, stop );

            throw new InvalidOperationException( "The read must be cancelled" );
        }
    }

    /// <summary>A verified freeze takes only a verified direct read, and never falls back to the portal.</summary>
    [Theory]
    [InlineData( "unavailable" )]
    [InlineData( "unverified" )]
    [InlineData( "failed" )]
    public async Task AVerifiedFreezeNeverFallsBackToUnverifiedPixelsOrThePortal( string mode )
    {
        var direct = mode == "unavailable"
            ? null
            : new FakeDesktopCapture( mode == "unverified"
                ? new( FakeDesktopCapture.Solid( 64, 32, 255, 0, 0 ), false, null )
                : new( null, false, new DiagnosticWorkerNotice( "the frame failed" ) ) );

        var lifecycle = new AcquisitionLifecycle( _ => throw new InvalidOperationException( "No pixels were acquired" ),
            _ => throw new InvalidOperationException( "A verified freeze must not ask for portal approval" ) );

        var result = await new ZoomCaptureService( TimeProvider.System, direct: direct )
            .CaptureAsync( TestContext.Current.CancellationToken, lifecycle: lifecycle, requireVerified: true )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        Assert.False( result.Verified );
        Assert.Null( result.Png );
        Assert.Null( result.Pixels );
        Assert.StartsWith( "Freeze screen requires a verified capture of this output. ", result.Failure?.Format( UiText.English ), StringComparison.Ordinal );
    }

    /// <summary>
    /// The overlay is already hidden when the worker starts, after the settle where only a frame callback confirmed it, so the read starts at
    /// once and publishes native pixels once acquired; an unverified read still serves a zoom.
    /// </summary>
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task AReadIsPublishedOnceItsPixelsAreAcquired( bool verified )
    {
        var pixels = FakeDesktopCapture.Solid( 64, 32, 255, 0, 0 );
        var direct = new FakeDesktopCapture( new( pixels, verified, null ) );
        var acquired = 0;
        var lifecycle = new AcquisitionLifecycle( _ =>
        {
            Assert.Equal( 1, direct.Calls );
            acquired++;

            return Task.CompletedTask;
        }, _ => throw new InvalidOperationException( "No portal" ) );

        var result = await new ZoomCaptureService( TimeProvider.System, direct: direct )
            .CaptureAsync( TestContext.Current.CancellationToken, allowPortal: false, lifecycle: lifecycle )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        Assert.Equal( (verified, 1, 1), (result.Verified, direct.Calls, acquired) );
        Assert.Equal( pixels, result.Pixels );
        Assert.Null( result.Failure?.Format( UiText.English ) );
    }

    [Fact]
    public async Task ACanceledCaptureNeverReads( )
    {
        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 64, 32, 255, 0, 0 ), true, null ) );
        using var stop = new CancellationTokenSource( );
        await stop.CancelAsync( );
        var service = new ZoomCaptureService( TimeProvider.System, direct: direct );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => service.CaptureAsync( stop.Token ) );

        Assert.Equal( 0, direct.Calls );
    }

    /// <summary>A freeze of every monitor reads the other monitors after the toolbar's, in order, before the overlay may show again.</summary>
    [Fact]
    public async Task EveryOtherMonitorIsReadBeforeThePixelsArePublished( )
    {
        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 64, 32, 255, 0, 0 ), true, null ) );
        direct.Outputs["DP-2"] = new( FakeDesktopCapture.Solid( 32, 32, 0, 255, 0 ), true, null );
        direct.Outputs["DP-3"] = new( null, false, new DiagnosticWorkerNotice( "DP-3 failed" ) );
        var lifecycle = new AcquisitionLifecycle( _ =>
        {
            Assert.Equal( [null, "DP-2", "DP-3"], direct.Requested );

            return Task.CompletedTask;
        }, _ => throw new InvalidOperationException( "No portal" ) );

        var result = await new ZoomCaptureService( TimeProvider.System, direct: direct )
            .CaptureAsync( TestContext.Current.CancellationToken, allowPortal: false, lifecycle: lifecycle, requireVerified: true, tiles: ["DP-2", "DP-3"] )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        Assert.Equal( [32, 0], result.Tiles.Select( tile => tile.Pixels?.Width ?? 0 ) );
        Assert.Equal( "DP-3 failed", result.Tiles[1].Failure?.Format( UiText.English ) );
    }

    /// <summary>Where nothing can read the desktop and the portal is not allowed, the zoom gets no pixels and says so.</summary>
    [Fact]
    public async Task WithoutDirectCaptureOrThePortalNothingIsPublished( )
    {
        var direct = new FakeDesktopCapture( new( null, false, new DiagnosticWorkerNotice( "The compositor offers no direct capture protocol" ), true ) );
        var lifecycle = new AcquisitionLifecycle( _ => throw new InvalidOperationException( "No pixels were acquired" ),
            _ => throw new InvalidOperationException( "No portal" ) );

        var result = await new ZoomCaptureService( TimeProvider.System, direct: direct )
            .CaptureAsync( TestContext.Current.CancellationToken, allowPortal: false, lifecycle: lifecycle )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        Assert.Null( result.Pixels );
        Assert.Null( result.Png );
        Assert.Equal( "The compositor offers no direct capture protocol", result.Failure?.Format( UiText.English ) );
    }
}
