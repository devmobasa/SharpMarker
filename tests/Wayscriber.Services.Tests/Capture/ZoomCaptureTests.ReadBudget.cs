using Wayscriber.Domain;
using Wayscriber.Services.Capture;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

/// <summary>
/// The budget's cutoff for the direct reads: the capture's clock when it has each read in hand, whether or not the budget's timer has fired
/// yet. A read past it is the reads timing out and no read starts after it; the caller's cancel always wins over it.
/// </summary>
public sealed partial class ZoomCaptureTests
{
    /// <summary>
    /// A read can end its cancellable wait in time and still copy the frame as the budget ends. Its pixels are the reads timing out, on the
    /// toolbar's monitor with no tile after it or the last tile alike, and whether or not the budget's timer has fired yet: the cutoff is
    /// the capture's clock when it has the reads, not the timer's callback. The owner is never asked to take them.
    /// </summary>
    [Theory]
    [InlineData( null, false )]
    [InlineData( null, true )]
    [InlineData( "DP-2", false )]
    [InlineData( "DP-2", true )]
    public async Task PixelsCopiedAsTheBudgetEndsAreATimeout( string? outlasting, bool timerPending )
    {
        var lifecycle = new AcquisitionLifecycle( _ => throw new InvalidOperationException( "No pixels were acquired" ),
            _ => throw new InvalidOperationException( "No portal" ) );

        var result = await CaptureCopyingAsync( outlasting, ZoomCaptureTiming.Default.Total, timerPending, lifecycle );

        Assert.Null( result.Pixels );
        Assert.Equal( WorkerNoticeId.DesktopBackgroundTimeout, Assert.IsType<FixedWorkerNotice>( result.Failure ).Kind );
    }

    /// <summary>Reads the capture has in hand just inside the budget are the capture, on the toolbar's monitor and the last tile alike.</summary>
    [Theory]
    [InlineData( null )]
    [InlineData( "DP-2" )]
    public async Task PixelsCopiedJustInsideTheBudgetAreTheCapture( string? outlasting )
    {
        var copy = ZoomCaptureTiming.Default.Total - TimeSpan.FromMilliseconds( 1 );

        var result = await CaptureCopyingAsync( outlasting, copy, timerPending: false, lifecycle: null );

        Assert.NotNull( result.Pixels );
        Assert.Null( result.Failure?.Format( UiText.English ) );
        Assert.Equal( outlasting is null ? 0 : 1, result.Tiles.Count( tile => tile.Pixels is not null ) );
    }

    /// <summary>
    /// Once the budget has passed no further monitor is read, though the timer has not fired yet: a toolbar read that ran out leaves both
    /// tiles unread, a first tile that ran out the second.
    /// </summary>
    [Theory]
    [InlineData( null )]
    [InlineData( "DP-2" )]
    public async Task NoMonitorIsReadOnceTheBudgetHasPassed( string? outlasting )
    {
        var clock = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        var direct = new OutlastingDesktopCapture( clock, outlasting, ZoomCaptureTiming.Default.Total, timerPending: true );

        var result = await new ZoomCaptureService( clock, direct: direct )
            .CaptureAsync( TestContext.Current.CancellationToken, allowPortal: false, tiles: ["DP-2", "DP-3"] )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        Assert.Equal( WorkerNoticeId.DesktopBackgroundTimeout, Assert.IsType<FixedWorkerNotice>( result.Failure ).Kind );
        Assert.Equal( ReadsUpTo( outlasting ), direct.Requested );
    }

    /// <summary>The outputs read up to the one whose copy outlasted the budget: the toolbar's monitor, null, and the tile that ran out.</summary>
    private static List<string?> ReadsUpTo( string? outlasting ) => outlasting is null ? [null] : [null, outlasting];

    /// <summary>A read that fails as the budget passes is the reads timing out too, never a reason to ask the person through the portal.</summary>
    [Fact]
    public async Task AReadThatFailsAsTheBudgetPassesIsATimeoutNotAPortalRequest( )
    {
        var clock = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        var direct = new OutlastingDesktopCapture( clock, null, ZoomCaptureTiming.Default.Total, timerPending: true ) { Fails = true };
        var lifecycle = new AcquisitionLifecycle( _ => throw new InvalidOperationException( "No pixels were acquired" ),
            _ => throw new InvalidOperationException( "The portal must not be asked once the budget has passed" ) );

        var result = await new ZoomCaptureService( clock, direct: direct )
            .CaptureAsync( TestContext.Current.CancellationToken, lifecycle: lifecycle )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        Assert.Equal( WorkerNoticeId.DesktopBackgroundTimeout, Assert.IsType<FixedWorkerNotice>( result.Failure ).Kind );
    }

    /// <summary>
    /// A caller who cancels as the budget passes gets the cancellation, never the background timing out: after a read that took pixels or
    /// one that failed, and even when the cancel comes as the capture reads its clock.
    /// </summary>
    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    public async Task ACallerWhoCancelsAsTheBudgetPassesIsNotATimeout( bool fails, bool asTheClockIsRead )
    {
        var clock = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        Action cancel = asTheClockIsRead ? ( ) => clock.OnStamp = stop.Cancel : stop.Cancel;
        var direct = new OutlastingDesktopCapture( clock, null, ZoomCaptureTiming.Default.Total, timerPending: true ) { Fails = fails, Copied = cancel };

        var work = new ZoomCaptureService( clock, direct: direct ).CaptureAsync( stop.Token, allowPortal: false, requireVerified: fails );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => work.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );
    }

    /// <summary>An unbounded budget never ends the reads: a read the capture has at once is the capture.</summary>
    [Fact]
    public async Task AnUnboundedBudgetNeverEndsTheReads( )
    {
        var clock = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        var unbounded = new ZoomCaptureTiming( Timeout.InfiniteTimeSpan, ZoomCaptureTiming.Default.Exact );
        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( 8, 8, 0, 0, 255 ), true, null ) );

        var result = await new ZoomCaptureService( clock, unbounded, direct )
            .CaptureAsync( TestContext.Current.CancellationToken, allowPortal: false )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        Assert.NotNull( result.Pixels );
        Assert.Null( result.Failure?.Format( UiText.English ) );
    }

    /// <summary>
    /// No tile starts once the budget has passed, even when it passes between one read and the next, here as the capture asks for the
    /// next monitor's name with the timer pending: passing before the first tile leaves both unread, before the second the second.
    /// </summary>
    [Theory]
    [InlineData( 0 )]
    [InlineData( 1 )]
    public async Task NoTileStartsAfterTheBudgetPassesBetweenReads( int passesBefore )
    {
        var clock = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        var direct = new OutlastingDesktopCapture( clock, "none", TimeSpan.Zero, timerPending: true );
        string[] names = ["DP-2", "DP-3"];
        var tiles = new PassingOutputs( clock, names, passesBefore );

        var result = await new ZoomCaptureService( clock, direct: direct )
            .CaptureAsync( TestContext.Current.CancellationToken, allowPortal: false, tiles: tiles )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        Assert.Equal( WorkerNoticeId.DesktopBackgroundTimeout, Assert.IsType<FixedWorkerNotice>( result.Failure ).Kind );
        Assert.Equal( [null, .. names.Take( passesBefore )], direct.Requested );
    }

    /// <summary>
    /// The caller's cancel wins before it has reached the budget's token too: a read that fails as the caller cancels, handed back while
    /// the cancel is still on its way to the reads, is the caller's cancellation, never a failed freeze.
    /// </summary>
    [Fact]
    public async Task ACallerWhoseCancelHasNotReachedTheReadsYetIsStillACancellation( )
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var direct = new FailingAsTheCallerCancels( stop.Token );
        var work = new ZoomCaptureService( TimeProvider.System, direct: direct ).CaptureAsync( stop.Token, allowPortal: false, requireVerified: true );
        await direct.Started.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        await stop.CancelAsync( );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => work.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );
    }

    /// <summary>Monitor names whose enumeration moves the clock past the budget, timers pending, just before the name at one index.</summary>
    private sealed class PassingOutputs( ManualTimeProvider clock, IReadOnlyList<string> names, int passesBefore ) : IReadOnlyList<string>
    {
        public int Count => names.Count;

        public string this[int index] => names[index];

        public IEnumerator<string> GetEnumerator( )
        {
            for ( var index = 0; index < names.Count; index++ )
            {
                if ( index == passesBefore )
                {
                    clock.Timestamp += ( long ) (ZoomCaptureTiming.Default.Total.TotalSeconds * clock.TimestampFrequency);
                }

                yield return names[index];
            }
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator( ) => GetEnumerator( );
    }

    /// <summary>
    /// A read that fails as the caller cancels. Its registration on the caller's token comes after the capture linked its budget to that
    /// token, so it runs first: the capture has the failed read while the budget's token is not cancelled yet.
    /// </summary>
    private sealed class FailingAsTheCallerCancels( CancellationToken caller ) : IDesktopCapture
    {
        public bool Available => true;

        internal TaskCompletionSource Started { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        public Task<DirectCaptureResult> CaptureAsync( TimeSpan budget, CancellationToken stop, string? output = null )
        {
            var read = new TaskCompletionSource<DirectCaptureResult>( );
            caller.Register( ( ) => read.SetResult( new( null, false, new DiagnosticWorkerNotice( "the frame failed" ) ) ) );
            Started.SetResult( );

            return read.Task;
        }
    }

    /// <summary>A capture whose read of one output, the toolbar's monitor with no tile when it is null, copies for as long as given.</summary>
    private static Task<ZoomCaptureResult> CaptureCopyingAsync( string? outlasting, TimeSpan copy, bool timerPending, AcquisitionLifecycle? lifecycle )
    {
        var clock = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        IReadOnlyList<string> tiles = outlasting is null ? [] : [outlasting];
        var direct = new OutlastingDesktopCapture( clock, outlasting, copy, timerPending );

        return new ZoomCaptureService( clock, direct: direct )
            .CaptureAsync( TestContext.Current.CancellationToken, allowPortal: false, lifecycle: lifecycle, tiles: tiles )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
    }

    /// <summary>Verified pixels for every output, or a failure for each; the read of one output takes the clock on by its copy's length.</summary>
    private sealed class OutlastingDesktopCapture( ManualTimeProvider clock, string? outlasting, TimeSpan copy, bool timerPending ) : IDesktopCapture
    {
        public bool Available => true;

        /// <summary>What the caller does once the copy has moved the clock on.</summary>
        internal Action? Copied { get; init; }

        /// <summary>Whether each read fails without pixels rather than returning verified ones.</summary>
        internal bool Fails { get; init; }

        /// <summary>The outputs asked for, in order; the toolbar's monitor is null.</summary>
        internal List<string?> Requested { get; } = [];

        public Task<DirectCaptureResult> CaptureAsync( TimeSpan budget, CancellationToken stop, string? output = null )
        {
            stop.ThrowIfCancellationRequested( );
            Requested.Add( output );
            if ( output == outlasting )
            {
                Copy( );
                Copied?.Invoke( );
            }

            return Task.FromResult( Result( ) );
        }

        /// <summary>Moves the clock on; with the timer pending, as a timer callback that has not run yet, no timer fires.</summary>
        private void Copy( )
        {
            if ( timerPending )
            {
                clock.Timestamp += ( long ) (copy.TotalSeconds * clock.TimestampFrequency);

                return;
            }

            clock.Advance( copy );
        }

        private DirectCaptureResult Result( )
        {
            if ( Fails )
            {
                return new( null, false, new DiagnosticWorkerNotice( "the frame failed" ) );
            }

            return new( FakeDesktopCapture.Solid( 8, 8, 0, 0, 255 ), true, null );
        }
    }
}
