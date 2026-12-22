using global::Wayland;
using Microsoft.Extensions.Logging;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Platform.Wayland;

/// <summary>What a direct capture produced: a frame to read and dispose, or why there is none.</summary>
/// <param name="Unavailable">No direct capture protocol is offered, or it is turned off; not a failure of the capture itself.</param>
/// <param name="Ended">The capture was canceled or its overlay closed, so no fallback should follow.</param>
public sealed record DesktopCaptureResult( DesktopFrame? Frame, WorkerNotice? Failure, bool Unavailable = false, bool Ended = false );

/// <summary>
/// Reads an output's pixels in process, on the overlay's own connection and owner thread, without ever waiting for them: requests go
/// out, the compositor's answers arrive through the owner loop, and one absolute deadline bounds the capture. ext-image-copy-capture
/// comes first, then wlr-screencopy; each attempt gets a fair share of the time left, so a stalled one leaves time for the next. A capture
/// whose output changed or disappeared meanwhile is refused rather than trusted.
/// </summary>
internal sealed partial class DesktopCapture( WaylandConnection connection, TimeProvider time, ILogger logger, string? forced ) : IDisposable
{
    /// <summary>Forces one backend for tests and owner checks: <c>ext</c>, <c>wlr</c> or <c>portal</c>, the last allowing no direct capture.</summary>
    internal const string ForceVariable = "WAYSCRIBER_CAPTURE";

    private readonly List<CaptureStorage> _storage = [];

    private Request? _request;

    private Attempt? _attempt;

    private bool _disposed;

    internal bool Busy => _request is not null;

    /// <summary>Receives the steps of the running capture, for the diagnostics trace.</summary>
    internal Action<string>? Trace { get; set; }

    private WaylandConnection Connection => connection;

    /// <summary>When the current attempt runs out of time.</summary>
    internal TimeSpan? NextDelay => _attempt is { } attempt
        ? TimeSpan.FromSeconds( Math.Max( 0, attempt.Deadline - time.GetTimestamp( ) ) / ( double ) time.TimestampFrequency )
        : null;

    /// <summary>The direct backends this compositor offers, in the order they are tried, after any forced choice.</summary>
    internal IReadOnlyList<string> Backends => BackendsOf( connection, forced );

    /// <summary>The direct backends a connection offers, after any forced choice; it reads only bound globals, so any thread may ask.</summary>
    internal static IReadOnlyList<string> BackendsOf( WaylandConnection connection, string? forced )
    {
        var available = new List<string>( );
        if ( connection is { CopyCapture: not null, OutputCaptureSources: not null, Shm: not null } )
        {
            available.Add( "ext" );
        }

        if ( connection is { Screencopy: not null, Shm: not null } )
        {
            available.Add( "wlr" );
        }

        return forced switch
        {
            LocalNames.Ext or LocalNames.Wlr => [.. available.Where( backend => backend == forced )],
            LocalNames.Portal => [],
            _ => available
        };
    }

    /// <summary>
    /// Starts capturing <paramref name="output"/> as it is now; <paramref name="done"/> runs on the owner thread exactly once, unless
    /// another capture is still running, which this refuses by returning false.
    /// </summary>
    internal bool Start( WaylandConnection.OutputHost output, TimeSpan budget, Action<DesktopCaptureResult> done )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );
        if ( _request is not null )
        {
            return false;
        }

        var backends = new Queue<string>( Backends );
        if ( backends.Count == 0 )
        {
            done( new( null, forced == LocalNames.Portal ? WorkerNoticeId.NativeCaptureDisabled : WorkerNoticeId.NativeCaptureUnavailable, true ) );

            return true;
        }

        var deadline = time.GetTimestamp( ) + ( long ) (time.TimestampFrequency * budget.TotalSeconds);
        _request = new( output, output.Geometry.Generation, output.Committed, deadline, backends, done );
        Next( );

        return true;
    }

    /// <summary>Ends the current capture, if any, without a result for anyone to read.</summary>
    internal void Cancel( )
    {
        if ( _request is not { } request )
        {
            return;
        }

        Abort( );
        Finish( request, new( null, WorkerNoticeId.CaptureCanceled, Ended: true ) );
    }

    /// <summary>
    /// On the owner loop: a capture whose output went away or changed ends at once, before any later attempt can use the released output;
    /// an attempt past its time is abandoned, and the next backend gets what is left.
    /// </summary>
    internal void Tick( )
    {
        if ( _request is { } changed && Changed( changed ) )
        {
            Abort( );
            Finish( changed, new( null, WorkerNoticeId.NativeCaptureOutputChanged ) );

            return;
        }

        if ( _attempt is not { } attempt || time.GetTimestamp( ) < attempt.Deadline )
        {
            return;
        }

        _request!.Errors.Add( new CaptureBackendFailedNotice( attempt.Name, WorkerNoticeId.NativeAttemptTimeout ) );
        Abort( );
        Next( );
    }

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        if ( _request is { } request )
        {
            Abort( );
            Finish( request, new( null, WorkerNoticeId.NativeCaptureOverlayClosed, Ended: true ) );
        }

        foreach ( var storage in _storage )
        {
            storage.Retire( );
        }

        _storage.Clear( );
    }

    private void Next( )
    {
        var request = _request!;
        if ( Changed( request ) )
        {
            Finish( request, new( null, WorkerNoticeId.NativeCaptureOutputChanged ) );

            return;
        }

        while ( request.Backends.TryDequeue( out var backend ) )
        {
            var now = time.GetTimestamp( );
            if ( now >= request.Deadline )
            {
                break;
            }

            // Each remaining backend gets an equal share of the time left, so a stalled one leaves time for the next.
            var deadline = now + (request.Deadline - now) / (request.Backends.Count + 1);
            Attempt attempt = backend == LocalNames.Ext
                ? new ExtAttempt( this, request.Output.Output, deadline )
                : new WlrAttempt( this, request.Output.Output, request.Geometry?.Transform, deadline );

            try
            {
                _attempt = attempt;
                attempt.Begin( );

                return;
            }
            catch ( WaylandException error )
            {
                logger.LogWarning( error, "Starting the {Backend} capture failed.", backend );
                request.Errors.Add( new CaptureBackendFailedNotice( backend, new DiagnosticWorkerNotice( error.Message ) ) );
                Abort( );
            }
        }

        WorkerNotice failure = new FixedWorkerNotice( WorkerNoticeId.NativeCaptureTimeout );
        if ( request.Errors.Count > 0 )
        {
            failure = new CaptureBackendsFailedNotice( [.. request.Errors] );
        }

        Finish( request, new( null, failure ) );
    }

    /// <summary>The current attempt's frame is ready in <paramref name="storage"/>.</summary>
    private void Ready( Attempt attempt, CaptureStorage storage, OutputTransform transform, bool yInvert )
    {
        if ( !ReferenceEquals( attempt, _attempt ) )
        {
            return;
        }

        var request = _request!;
        attempt.Close( );
        _attempt = null;
        if ( Changed( request ) )
        {
            Retire( storage );
            Finish( request, new( null, WorkerNoticeId.NativeCaptureOutputChanged ) );

            return;
        }

        var upright = CaptureOrientation.Upright( storage.Width, storage.Height, transform );
        var verified = request.Geometry?.OrientedMode is { } mode && mode.Width == upright.Width && mode.Height == upright.Height;
        Finish( request, new( new( storage, transform, yInvert, attempt.Name, verified, OutputGeometry.Capture( request.Geometry ) ), null ) );
    }

    /// <summary>The current attempt failed; its storage is retired and the next backend is tried.</summary>
    private void Failed( Attempt attempt, WorkerNotice reason )
    {
        if ( !ReferenceEquals( attempt, _attempt ) )
        {
            return;
        }

        _request!.Errors.Add( new CaptureBackendFailedNotice( attempt.Name, reason ) );
        Abort( );
        Next( );
    }

    /// <summary>Free storage of exactly this shape, or new storage. Storage a frame still leases, or that was retired, is never reused.</summary>
    private CaptureStorage Storage( int width, int height, int stride, WlShm.FormatEnum format )
    {
        foreach ( var stale in _storage
                     .Where( storage => storage.Free && !storage.Matches( width, height, stride, format ) )
                     .ToList( ) )
        {
            Retire( stale );
        }

        if ( _storage.FirstOrDefault( storage => storage.Free && storage.Matches( width, height, stride, format ) ) is { } reused )
        {
            return reused;
        }

        var created = new CaptureStorage( ( WlShm ) connection.Shm!, width, height, stride, format );
        _storage.Add( created );

        return created;
    }

    private void Retire( CaptureStorage storage )
    {
        storage.Retire( );
        _storage.Remove( storage );
    }

    /// <summary>A removed output's proxy is released, and a changed one would give pixels of another layout.</summary>
    private static bool Changed( Request request ) => request.Output.IsRemoved || request.Output.Geometry.Generation != request.Generation;

    private void Abort( )
    {
        if ( _attempt is not { } attempt )
        {
            return;
        }

        _attempt = null;
        attempt.Close( );
        if ( attempt.Storage is { } storage )
        {
            Retire( storage );
        }
    }

    private void Finish( Request request, DesktopCaptureResult result )
    {
        if ( !ReferenceEquals( _request, request ) )
        {
            return;
        }

        _request = null;
        request.Done( result );
    }

    private sealed record Request(
        WaylandConnection.OutputHost Output,
        long Generation,
        OutputGeometry? Geometry,
        long Deadline,
        Queue<string> Backends,
        Action<DesktopCaptureResult> Done )
    {
        public List<WorkerNotice> Errors { get; } = [];
    }

    /// <summary>
    /// The preferred offered format: BGRA in memory first, then RGBA, and those with ten bits a colour, which are cut to eight, only when
    /// no other is offered; null when none is accepted.
    /// </summary>
    internal static WlShm.FormatEnum? Choose( IEnumerable<WlShm.FormatEnum> offered )
    {
        WlShm.FormatEnum[] preference =
        [
            WlShm.FormatEnum.Xrgb8888, WlShm.FormatEnum.Argb8888, WlShm.FormatEnum.Xbgr8888,
            WlShm.FormatEnum.Abgr8888, WlShm.FormatEnum.Xrgb2101010, WlShm.FormatEnum.Argb2101010, WlShm.FormatEnum.Xbgr2101010,
            WlShm.FormatEnum.Abgr2101010
        ];

        var set = offered.ToHashSet( );

        return preference
            .Where( set.Contains )
            .Select( format => ( WlShm.FormatEnum? ) format )
            .FirstOrDefault( );
    }

    /// <summary>One backend's try at the capture. It owns its protocol objects and the storage it attached.</summary>
    private abstract class Attempt( DesktopCapture owner, long deadline )
    {
        protected DesktopCapture Owner => owner;

        internal long Deadline => deadline;

        internal CaptureStorage? Storage { get; set; }

        internal abstract string Name { get; }

        internal abstract void Begin( );

        /// <summary>Destroys this attempt's protocol objects with their destroy requests; safe to call more than once.</summary>
        internal abstract void Close( );
    }
}

file static class LocalNames
{
    internal const string Ext = "ext";

    internal const string Portal = "portal";

    internal const string Wlr = "wlr";
}
