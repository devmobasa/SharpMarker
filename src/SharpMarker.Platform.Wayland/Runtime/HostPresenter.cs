using System.Diagnostics;
using global::PresentationTime;
using global::Wayland;
using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Rendering;
using SkiaSharp;

namespace SharpMarker.Platform.Wayland;

/// <summary>
/// Paints and submits one kind of host's frames on the owner thread: the host's buffer chain at its size and scale, a free buffer, the
/// frame painted into it, and the commit with its regions, damage and frame callback. The toolbar's monitor and the other monitors share
/// this path; each kind says what its frame paints, when it may paint and what its commit carries besides. A kind that
/// <paramref name="holds"/> paints a render that waited for its frame callback just before the monitor's next refresh (see
/// <see cref="RenderDeadline"/>).
/// </summary>
internal abstract class HostPresenter( WaylandConnection connection, WaylandRuntimeOptions options, ILogger logger, Action requestFrame,
    TimeProvider time, bool holds )
{
    /// <summary>Paints and commits the host's next frame when it is due; a frame that shows nothing new is not committed.</summary>
    internal void Paint( OverlayHost host )
    {
        if ( IsHeld( host ) )
        {
            return;
        }

        var aim = host.Deadline.Release( );
        if ( !TryBeginFrame( host ) )
        {
            return;
        }

        host.Retired.RemoveAll( chain => chain.Released );
        var slot = host.Buffers!.Acquire( );
        if ( slot is null )
        {
            host.WaitingBuffer = true;
            host.Surface.Frames.DeferRender( );

            return;
        }

        host.WaitingBuffer = false;
        var submitted = false;
        try
        {
            var transparent = Hiding;
            var started = Stopwatch.GetTimestamp( );
            var result = Render( host, slot.Buffer.Bitmap, transparent );
            host.Deadline.Painted( ( long ) Stopwatch.GetElapsedTime( started ).TotalNanoseconds );
            if ( result.Regions.IsEmpty )
            {
                host.Dirty = false;

                return;
            }

            Submit( host, slot, result, transparent );
            submitted = true;
            host.Deadline.Committed( transparent ? null : aim );
            Submitted( host, slot, result, transparent );
            host.Committed = slot.Buffer.Bitmap;
            host.Take( transparent ? HostFrameEvent.CommittedTransparent : HostFrameEvent.CommittedNormal );
            host.Dirty = false;
        }
        finally
        {
            if ( !submitted )
            {
                Unsubmitted( host );
                slot.Busy = false;
            }
        }
    }

    /// <summary>
    /// A frame that committed nothing asked for no callback. One that an earlier commit asked for, as a restore does, still comes, and what
    /// waits for it waits on; only with none outstanding is what waits for a frame settled now. Without frame callbacks a frame showing
    /// nothing new can follow a restore before its callback comes.
    /// </summary>
    private void Unsubmitted( OverlayHost host )
    {
        if ( host.Surface.Frames.HasCallback )
        {
            return;
        }

        host.Surface.Frames.Abandon( );
        Abandoned?.Invoke( );
    }

    /// <summary>
    /// Paces the host's next frame after its callback: a render that waited for it, or anything changed meanwhile, paints with every host's
    /// next turn, or just before the monitor's next refresh where the host holds it.
    /// </summary>
    internal void Complete( OverlayHost host, long token )
    {
        var completion = host.Surface.Frames.CompleteFrameCallback( token );
        if ( completion.Accepted && holds )
        {
            var now = NowNanoseconds( );
            host.Deadline.Called( now, completion.HadPendingRender || host.Dirty, MayHold );
            Report( host.Deadline, host.Deadline.TakeTally( now, closing: false ) );
        }

        if ( completion.HadPendingRender )
        {
            requestFrame( );
        }
    }

    /// <summary>The overlay closes: the host's presentation feedback goes, and what its paced renders did since the last report is logged.</summary>
    internal void Closed( OverlayHost host )
    {
        Report( host.Deadline, host.Deadline.TakeTally( NowNanoseconds( ), closing: true ) );
        host.DestroyFeedbacks( );
    }

    /// <summary>
    /// Whether the host, when <paramref name="wanted"/>, can paint at once: it awaits no frame callback and no free buffer, and holds no
    /// render for its monitor's refresh. The owner loop polls without waiting only then.
    /// </summary>
    internal bool PaintsNow( OverlayHost host, bool wanted ) =>
        wanted && !host.Surface.Frames.IsAwaitingFrameCallback && !host.WaitingBuffer && !IsHeld( host );

    /// <summary>
    /// How long the owner loop polls: until <paramref name="earliest"/>, its next deadline, in whole milliseconds rounded up, or exactly
    /// until the host's held render is due when that comes sooner.
    /// </summary>
    internal PollWait NextPoll( OverlayHost host, TimeSpan? earliest )
    {
        var wait = PollWait.Until( earliest );
        if ( !MayHold || host.Deadline.Wait( NowNanoseconds( ) ) is not { } held )
        {
            return wait;
        }

        return wait.Sooner( held );
    }

    /// <summary>Whether the host's render waits for its monitor's refresh, so it is neither painted nor polled for without waiting.</summary>
    private bool IsHeld( OverlayHost host ) => MayHold && host.Deadline.IsHeld( NowNanoseconds( ) );

    /// <summary>A transparent frame over the whole buffer, which a capture shows on every monitor while it hides the overlay.</summary>
    internal static FrameResult TransparentFrame( SKBitmap bitmap )
    {
        bitmap.Erase( SKColors.Transparent );
        var rectangle = new Rect2( 0, 0, bitmap.Width, bitmap.Height );

        return new( rectangle, false, 0 ) { Regions = [rectangle] };
    }

    /// <summary>Whether a capture hides the overlay, so the frame painted now is a transparent one.</summary>
    protected abstract bool Hiding { get; }

    /// <summary>
    /// Whether the host paints now: something changed and nothing holds it back. It readies the host's chain through
    /// <see cref="EnsureChain"/> and schedules the render with the host's frame pacing, each kind of host in its own order.
    /// </summary>
    protected abstract bool TryBeginFrame( OverlayHost host );

    /// <summary>A chain for the host's new size or scale could not be made; the host paints on with the chain it has, if any.</summary>
    protected abstract void ChainRefused( OverlayHost host, Exception error );

    /// <summary>The host's raster geometry changed; <paramref name="previousUnits"/> is the scale of the chain it replaced.</summary>
    protected virtual void ChainReplaced( OverlayHost host, uint? previousUnits )
    {
    }

    /// <summary>Paints the host's frame into <paramref name="bitmap"/>: a transparent one while a capture hides the overlay.</summary>
    protected abstract FrameResult Render( OverlayHost host, SKBitmap bitmap, bool transparent );

    /// <summary>Sets what the commit applies with the frame, such as the input and opaque regions.</summary>
    protected abstract void Prepare( OverlayHost host, bool transparent );

    /// <summary>Whether the commit asks the compositor to say when it draws the frame.</summary>
    protected abstract bool WantsCallback( bool transparent );

    /// <summary>What the frame callback the commit asks for does when it comes.</summary>
    protected abstract WlCallback.IEvents CallbackEvents( OverlayHost host, WlCallback callback, long token, bool transparent );

    /// <summary>Asks, before the buffer is attached, for whatever else the commit carries.</summary>
    protected virtual void Committing( )
    {
    }

    /// <summary>The frame was committed.</summary>
    protected virtual void Submitted( OverlayHost host, BufferChain.Slot slot, FrameResult result, bool transparent )
    {
    }

    /// <summary>What else lets go when a frame is abandoned, besides the host's pacing and frame callback; made once, not for each frame.</summary>
    protected virtual Action? Abandoned => null;

    /// <summary>The host's chain at its size and scale; a size whose chain could not be made is not tried again until it changes.</summary>
    protected bool EnsureChain( OverlayHost host )
    {
        var units = host.Units( options.Fractional );
        var desired = (host.Surface.Size.Width, host.Surface.Size.Height, units);
        if ( host.Buffers is not null && host.Raster == desired || host.FailedRaster == desired )
        {
            return host.Buffers is not null;
        }

        BufferChain replacement;
        try
        {
            replacement = NewChain( host, desired );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            host.FailedRaster = desired;
            ChainRefused( host, error );

            return host.Buffers is not null;
        }

        uint? previousUnits = host.Buffers is null ? null : host.Raster.Units;
        var geometryChanged = host.Raster != desired;
        host.RetireBuffers( );
        host.Buffers = replacement;
        host.Raster = desired;
        host.FailedRaster = null;
        host.WaitingBuffer = false;
        host.Surface.Surface.SetBufferScale( options.Fractional ? 1 : host.Surface.Scale );
        host.ScaleViewport?.SetDestination( desired.Width, desired.Height );
        if ( geometryChanged )
        {
            ChainReplaced( host, previousUnits );
        }

        return true;
    }

    /// <summary>Commits the frame with its regions, its damage and, when it asks for one, a frame callback.</summary>
    private void Submit( OverlayHost host, BufferChain.Slot slot, FrameResult result, bool transparent )
    {
        Prepare( host, transparent );
        host.Surface.Frames.Submit( token =>
        {
            if ( WantsCallback( transparent ) )
            {
                var callback = host.Surface.Surface.Frame( );
                host.Surface.Frames.Track( callback, transparent );
                callback.Events = CallbackEvents( host, callback, token, transparent );
            }

            if ( holds && !transparent )
            {
                SampleRefresh( host );
            }

            Committing( );
            host.Surface.Attach( slot.Buffer.Buffer, result.Regions, host.Raster.Units / ( float ) OverlayHost.ScaleUnitsPerInteger );
            host.Surface.Surface.Commit( );
        }, Abandoned );
    }

    /// <summary>A buffer chain for a host at a logical size and scale; a released buffer paints again if every one was busy.</summary>
    private BufferChain NewChain( OverlayHost host, (int Width, int Height, uint Units) desired ) =>
        new( connection.Shm!, BufferScale.Pixels( desired.Width, desired.Units ), BufferScale.Pixels( desired.Height, desired.Units ), options.BufferCount,
            options.LockPages, logger, bitmap => host.Composer.ReleaseTarget( bitmap ), ( ) =>
            {
                if ( host.WaitingBuffer )
                {
                    host.WaitingBuffer = false;
                    requestFrame( );
                }
            } );

    /// <summary><c>CLOCK_MONOTONIC</c>'s id, the clock the owner's timestamps count on Linux.</summary>
    private const uint MonotonicClock = 1;

    private const long NanosecondsPerSecond = 1_000_000_000;

    private const long NanosecondsPerMillisecond = 1_000_000;

    /// <summary>The log line of a tally of paced renders.</summary>
    private const string PacedFramesMessage = "Paced frames: {Held} held for the {RefreshHz:F3} Hz refresh, {Missed} with a late callback; " +
        "painted at the callback: {Unknown} with no current refresh, {Short} too close to it, {Unpaced} unpaced. Lead {LeadMs:F2} ms, " +
        "presentation clock {Clock}.";

    /// <summary>
    /// Whether a render may wait for the monitor's refresh: the host is a kind that holds, frame callbacks pace it, the compositor reports
    /// presentation on the owner's clock, and no capture hides the overlay.
    /// </summary>
    private bool MayHold => holds && options.FrameCallbacks && connection.PresentationClock == MonotonicClock && !Hiding;

    /// <summary>The owner's clock in nanoseconds, comparable with presentation times on <see cref="MonotonicClock"/>.</summary>
    private long NowNanoseconds( ) => ( long ) (( Int128 ) time.GetTimestamp( ) * NanosecondsPerSecond / time.TimestampFrequency);

    /// <summary>Logs what the host's paced renders did, so whether they are held for the refresh shows in the log.</summary>
    private void Report( RenderDeadline deadline, RenderDeadline.Tally? taken )
    {
        if ( taken is not { } tally )
        {
            return;
        }

        var refreshHz = deadline.Refresh > 0 ? NanosecondsPerSecond / ( double ) deadline.Refresh : 0;
        var leadMs = deadline.Lead / ( double ) NanosecondsPerMillisecond;
        logger.LogInformation( PacedFramesMessage, tally.Held, refreshHz, tally.Missed, tally.Unknown, tally.Short, tally.Unpaced, leadMs,
            connection.PresentationClock );
    }

    /// <summary>Asks for the commit's presentation feedback when the host's refresh is unknown or due to be sampled again.</summary>
    private void SampleRefresh( OverlayHost host )
    {
        var now = NowNanoseconds( );
        if ( connection.Presentation is not { } presentation || !MayHold || !host.Deadline.WantsSample( now ) )
        {
            return;
        }

        var feedback = presentation.Feedback( host.Surface.Surface );
        feedback.Events = new RefreshFeedback( this, host, feedback );
        host.Feedbacks.Add( feedback );
        host.Deadline.Requested( now );
    }

    /// <summary>An ordinary commit's presentation, which tells the host's deadline when its monitor refreshes.</summary>
    private sealed class RefreshFeedback( HostPresenter presenter, OverlayHost host, WpPresentationFeedback feedback ) : WpPresentationFeedback.IEvents
    {
        public void OnSyncOutput( WlOutput output )
        {
        }

        public void OnPresented( uint tvSecHi, uint tvSecLo, uint tvNsec, uint refresh, uint seqHi, uint seqLo, WpPresentationFeedback.KindEnum flags )
        {
            var presented = (( long ) tvSecHi << 32 | tvSecLo) * NanosecondsPerSecond + tvNsec;
            var vsync = (flags & WpPresentationFeedback.KindEnum.Vsync) != 0;
            host.Deadline.Presented( presented, refresh, vsync, presenter.NowNanoseconds( ) );

            Finish( );
        }

        public void OnDiscarded( ) => Finish( );

        private void Finish( )
        {
            host.Feedbacks.Remove( feedback );
            feedback.DestroyProxy( );
        }
    }
}
