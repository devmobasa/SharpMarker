using System.Collections.Immutable;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Wayscriber.Domain;
using Wayscriber.Interaction.Operations;

namespace Wayscriber.Services.Capture;

/// <param name="Total">The direct phase's budget. Portal consent waits separately for the person.</param>
/// <param name="Exact">The direct read's share.</param>
public sealed record ZoomCaptureTiming( TimeSpan Total, TimeSpan Exact )
{
    public static ZoomCaptureTiming Default { get; } = new( TimeSpan.FromSeconds( 2 ), TimeSpan.FromMilliseconds( 1500 ) );
}

/// <summary>A desktop capture: direct capture's raw pixels, or the PNG the portal returns.</summary>
public sealed record ZoomCaptureResult( byte[]? Png, bool Verified, WorkerNotice? Failure, RasterPixels? Pixels = null )
{
    /// <summary>The other monitors' direct reads, in the order asked, taken after the first read succeeded and before the overlay shows again.</summary>
    public ImmutableArray<DirectCaptureResult> Tiles { get; init; } = [];

    /// <summary>The toolbar monitor's output as its direct read found it, which a freeze of every monitor records among its tiles.</summary>
    public CaptureGeometry? Geometry { get; init; }

    /// <summary>The accepted portal crop has fewer pixels on an axis than the active output's native frame.</summary>
    public bool LowerResolution { get; init; }
}

/// <summary>
/// A hidden-overlay capture with a bounded direct phase; only an exact native raster is safe for annotated export. Where direct capture
/// fails, the unverified portal waits for the person's answer and maps the image to the active output.
/// </summary>
public sealed partial class ZoomCaptureService( TimeProvider time, ZoomCaptureTiming? timing = null, IDesktopCapture? direct = null,
    Func<CancellationToken, Task<PortalCaptureLayout?>>? portalLayout = null, ILogger? logger = null )
{
    private readonly TimeProvider _time = time;

    private readonly ILogger _logger = logger ?? NullLogger.Instance;

    private readonly ZoomCaptureTiming _timing = timing ?? ZoomCaptureTiming.Default;

    /// <param name="requireVerified">An explicit freeze takes only a verified direct read; it never falls back to the portal.</param>
    /// <param name="tiles">The other monitors that freeze too, by output name, read directly one after another while the overlay is hidden.</param>
    public async Task<ZoomCaptureResult> CaptureAsync( CancellationToken stop, bool allowPortal = true, AcquisitionLifecycle? lifecycle = null,
        bool requireVerified = false, IReadOnlyList<string>? tiles = null )
    {
        stop.ThrowIfCancellationRequested( );
        var reads = await ReadDirectAsync( requireVerified, tiles, stop )
            .ConfigureAwait( false );

        if ( reads is null )
        {
            return new( null, false, WorkerNoticeId.DesktopBackgroundTimeout );
        }

        if ( reads is { Read: { } taken, Pixels: { } pixels } )
        {
            await AcknowledgeAsync( lifecycle, stop )
                .ConfigureAwait( false );

            return new( null, taken.Verified, null, pixels ) { Tiles = reads.Tiles, Geometry = taken.Output };
        }

        var read = reads.Read;
        if ( requireVerified )
        {
            return new( null, false,
                new FreezeVerificationFailedNotice( read?.Failure ?? new FixedWorkerNotice(
                    read is null ? WorkerNoticeId.FreezeDirectUnavailable : WorkerNoticeId.FreezeReadInexact ) ) );
        }

        if ( allowPortal )
        {
            return await PortalAsync( lifecycle, stop )
                .ConfigureAwait( false );
        }

        return new( null, false, read?.Failure ?? new FixedWorkerNotice( WorkerNoticeId.DesktopBackgroundUnavailable ) );
    }

    /// <summary>
    /// The direct reads, which the overlay is hidden for: the toolbar monitor's and, when its pixels will do, the other monitors'. Only they
    /// run within the capture's budget. Null when they ran out of time: the budget, or the share of it a read keeps for itself. Only the
    /// caller's cancel goes on as a cancellation; nothing else can cancel them.
    /// </summary>
    private async Task<DirectReads?> ReadDirectAsync( bool requireVerified, IReadOnlyList<string>? tiles, CancellationToken stop )
    {
        if ( direct is null )
        {
            return new( null, null, [] );
        }

        var started = _time.GetTimestamp( );
        using var total = new CancellationTokenSource( _timing.Total, _time );
        using var linked = CancellationTokenSource.CreateLinkedTokenSource( total.Token, stop );
        var budget = new ReadBudget( _time, _timing.Total, started, stop, linked.Token );
        try
        {
            var read = await direct
                .CaptureAsync( _timing.Exact, budget.Token )
                .ConfigureAwait( false );

            budget.ThrowIfPassed( );

            if ( !IsUsable( read, requireVerified ) )
            {
                return new( read, null, [] );
            }

            var others = await ReadTiles( direct, tiles, budget )
                .ConfigureAwait( false );

            return new( read, read.Pixels, others );
        }
        catch ( OperationCanceledException ) when ( !stop.IsCancellationRequested )
        {
            return null;
        }
    }

    /// <summary>Whether a read's pixels will do for this capture: it has them, and they are verified where the capture requires it.</summary>
    private static bool IsUsable( DirectCaptureResult read, bool requireVerified ) => read.Pixels is not null && (read.Verified || !requireVerified);

    /// <summary>
    /// The direct reads' budget: when they started on the capture's clock, the caller's token, and <see cref="Token"/>, which the budget's
    /// timer or the caller cancels and every read is given.
    /// </summary>
    private readonly record struct ReadBudget( TimeProvider Time, TimeSpan Total, long Started, CancellationToken Caller, CancellationToken Token )
    {
        /// <summary>
        /// Ends the reads once the budget has passed on the capture's clock, whether or not its timer has fired yet: a read the capture
        /// has in hand only then is late too, whatever it found, and no read starts after it. It throws as the timer would. The caller's
        /// token is read after the clock, here and in the catch, so the caller's cancel wins whenever it came, even before it has reached
        /// <see cref="Token"/>.
        /// </summary>
        internal void ThrowIfPassed( )
        {
            if ( HasPassed )
            {
                throw new OperationCanceledException( Token );
            }

            Caller.ThrowIfCancellationRequested( );
            Token.ThrowIfCancellationRequested( );
        }

        /// <summary>Whether a bounded budget has passed on the capture's clock since the reads started; an unbounded one never does.</summary>
        private bool HasPassed => Total != Timeout.InfiniteTimeSpan && Time.GetElapsedTime( Started ) >= Total;
    }

    /// <summary>
    /// The owner's acknowledgement of pixels the direct reads took, after the budget: it waits on the caller alone, and an acknowledgement
    /// the owner drops is a cancellation, never the reads timing out.
    /// </summary>
    private static async Task AcknowledgeAsync( AcquisitionLifecycle? lifecycle, CancellationToken stop )
    {
        if ( lifecycle is not null )
        {
            await lifecycle
                .PixelsAcquired( stop )
                .ConfigureAwait( false );
        }

        stop.ThrowIfCancellationRequested( );
    }

    /// <summary>What the direct reads found: the toolbar monitor's read, if one was made, and the other monitors' when its pixels will do.</summary>
    /// <param name="Pixels">The toolbar monitor's pixels when this capture may use them, else null.</param>
    private sealed record DirectReads( DirectCaptureResult? Read, RasterPixels? Pixels, ImmutableArray<DirectCaptureResult> Tiles );

    /// <summary>
    /// The other monitors that freeze too, read one after another within the capture's budget while the overlay is still hidden on all of
    /// them; none starts once the budget has passed. A read that fails is a result like any other; the caller decides what a freeze without
    /// it may still do.
    /// </summary>
    private async Task<ImmutableArray<DirectCaptureResult>> ReadTiles( IDesktopCapture direct, IReadOnlyList<string>? outputs, ReadBudget budget )
    {
        if ( outputs is not { Count: > 0 } )
        {
            return [];
        }

        var reads = ImmutableArray.CreateBuilder<DirectCaptureResult>( outputs.Count );
        foreach ( var output in outputs )
        {
            budget.ThrowIfPassed( );

            var read = await direct
                .CaptureAsync( _timing.Exact, budget.Token, output )
                .ConfigureAwait( false );

            reads.Add( read );
        }

        budget.ThrowIfPassed( );

        return reads.MoveToImmutable( );
    }

    /// <summary>The portal's screenshot, unverified: it may ask the person, so the overlay first gives way.</summary>
    private async Task<ZoomCaptureResult> PortalAsync( AcquisitionLifecycle? lifecycle, CancellationToken stop )
    {
        try
        {
            var result = await PortalImageAsync( lifecycle, stop )
                .ConfigureAwait( false );

            var canceled = result.Failure is FixedWorkerNotice { Kind: WorkerNoticeId.CaptureCanceled };
            _logger.LogInformation( PortalOutcomeLog, result.Pixels is not null || result.Png is not null, canceled );

            return result;
        }
        catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
        {
            _logger.LogInformation( PortalOutcomeLog, false, true );

            throw;
        }
    }

    private const string PortalOutcomeLog = "Zoom capture path=portal success={Success} canceled={Canceled}";

    private async Task<ZoomCaptureResult> PortalImageAsync( AcquisitionLifecycle? lifecycle, CancellationToken stop )
    {
        if ( lifecycle is not null )
        {
            await lifecycle
                .InteractiveRequested( stop )
                .ConfigureAwait( false );
        }

        var portal = await new PortalCaptureService( _logger )
            .CaptureAsync( "full", stop )
            .ConfigureAwait( false );

        if ( !portal.Success )
        {
            return new( null, false, portal.Failure );
        }

        PortalCaptureLayout? layout = null;
        if ( portalLayout is not null )
        {
            layout = await portalLayout( stop )
                .ConfigureAwait( false );
        }

        var mapped = MapPortalImage( portal.Png!, layout );
        if ( (mapped.Pixels is not null || mapped.Png is not null) && lifecycle is not null )
        {
            await lifecycle
                .PixelsAcquired( stop )
                .ConfigureAwait( false );
        }

        stop.ThrowIfCancellationRequested( );

        return mapped;
    }
}
