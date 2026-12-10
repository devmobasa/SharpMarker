using Microsoft.Extensions.Logging;
using SharpMarker.Interaction.Operations;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

/// <summary>
/// A worker's request to read the overlay's output in process. The overlay's connection belongs to the owner thread, so the worker posts
/// this and waits. A frame nobody waits for any more goes straight back to the capture.
/// </summary>
/// <param name="Stop">The worker's token: once it ends, nobody waits for a read the owner has not started yet.</param>
internal sealed record DirectCaptureRequest( TimeSpan Budget, CancellationToken Stop, string? Output = null ) : OwnerResult
{
    private readonly TaskCompletionSource<DesktopCaptureResult> _result = new( TaskCreationOptions.RunContinuationsAsynchronously );

    private readonly Lock _gate = new( );

    private bool _abandoned;

    private bool _accepted;

    internal Task<DesktopCaptureResult> Result => _result.Task;

    /// <summary>The owner's answer, exactly once; later answers, and any answer after the worker stopped waiting, return their frame.</summary>
    internal void Answer( DesktopCaptureResult result )
    {
        lock ( _gate )
        {
            if ( _abandoned || !_result.TrySetResult( result ) )
            {
                result.Frame?.Dispose( );
            }
        }
    }

    /// <summary>The worker stopped waiting: a frame already answered is returned now, and one answered later on arrival.</summary>
    internal void Abandon( )
    {
        lock ( _gate )
        {
            _abandoned = true;
            if ( _result.Task.IsCompletedSuccessfully )
            {
                _result.Task.Result.Frame?.Dispose( );
            }
        }
    }

    /// <summary>
    /// The owner takes the request; from now on only its capture answers it. False when the worker has stopped waiting, or its token has
    /// ended while its abandonment is still on its way: the owner starts no read for it, as nothing would take the frame, and answers it as
    /// it answers a request with no overlay to read, an answer nobody reads.
    /// </summary>
    internal bool TryAccept( )
    {
        lock ( _gate )
        {
            _accepted = true;

            return !_abandoned && !Stop.IsCancellationRequested;
        }
    }

    /// <summary>
    /// Every result is disposed once handled, so only a request the owner never took is answered here: the owner stopped first, and the
    /// worker is told so.
    /// </summary>
    public override void Dispose( )
    {
        bool accepted;
        lock ( _gate )
        {
            accepted = _accepted;
        }

        if ( !accepted )
        {
            Answer( new( null, WorkerNoticeId.DirectOverlayClosed ) );
        }
    }
}

/// <summary>The worker stopped waiting for this request; the owner cancels its capture if it still runs.</summary>
internal sealed record DirectCaptureAbandoned( DirectCaptureRequest Request ) : OwnerResult;

internal sealed partial class CaptureCoordinator
{
    private DirectCaptureRequest? _directRequest;

    /// <summary>Direct captures started while the application runs, across showings; diagnostics snapshots report it.</summary>
    private int _desktopCaptures;

    /// <summary>
    /// Direct capture for a worker, made on the owner: whether the overlay can capture is read here, as the overlay is owner state. The
    /// worker waits on the owner, which runs the capture on the overlay's connection.
    /// </summary>
    internal IDesktopCapture DirectCapture( ) => new OverlayCapture( this, Overlay is { DesktopCaptureBackends.Count: > 0 } );

    /// <summary>Capture results for the owner: the region picker's windows, and direct capture requests and their abandonment.</summary>
    private void HandleDirect( OwnerResult result )
    {
        if ( result is WindowsFound found )
        {
            foreach ( var effect in _controller.ShowPickerWindows( found.Picker, found.Windows )
                         .Effects )
            {
                _host.Effects( effect );
            }

            return;
        }

        if ( result is DirectCaptureAbandoned abandoned )
        {
            if ( ReferenceEquals( _directRequest, abandoned.Request ) )
            {
                Overlay?.CancelDesktopCapture( );
            }

            return;
        }

        var request = ( DirectCaptureRequest ) result;
        if ( !request.TryAccept( ) || Overlay is not { } overlay )
        {
            request.Answer( new( null, WorkerNoticeId.DirectOverlayHidden, true ) );

            return;
        }

        if ( _directRequest is not null )
        {
            request.Answer( new( null, WorkerNoticeId.DirectBusy ) );

            return;
        }

        _directRequest = request;
        if ( !overlay.CaptureDesktop( request.Budget, captured =>
            {
                if ( ReferenceEquals( _directRequest, request ) )
                {
                    _directRequest = null;
                }

                request.Answer( captured );
            }, request.Output ) )
        {
            _directRequest = null;
            request.Answer( new( null, WorkerNoticeId.DirectBusy ) );

            return;
        }

        _desktopCaptures++;
    }

    /// <summary>The worker side: posts the request, waits, and turns the frame into managed pixels before returning it.</summary>
    private sealed class OverlayCapture( CaptureCoordinator capture, bool available ) : IDesktopCapture
    {
        public bool Available => available;

        public async Task<DirectCaptureResult> CaptureAsync( TimeSpan budget, CancellationToken stop, string? output = null )
        {
            var request = new DirectCaptureRequest( budget, stop, output );
            capture._completions.Post( request );
            DesktopCaptureResult captured;
            try
            {
                captured = await request
                    .Result.WaitAsync( stop )
                    .ConfigureAwait( false );
            }
            catch ( OperationCanceledException )
            {
                request.Abandon( );
                capture._completions.Post( new DirectCaptureAbandoned( request ) );

                throw;
            }

            if ( captured.Frame is not { } frame )
            {
                return new( null, false, captured.Failure, captured.Unavailable );
            }

            using ( frame )
            {
                var started = System.Diagnostics.Stopwatch.GetTimestamp( );
                capture.Overlay?.TraceWorker( LocalNames.RasterStart );
                var pixels = frame.ToRaster( );
                capture.Overlay?.TraceWorker( LocalNames.RasterDone );
                var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime( started );
                capture._logger.LogDebug( "Direct capture by {Backend}: {Width}x{Height} copied in {Milliseconds:F1} ms.", frame.Backend, frame.Width,
                    frame.Height, elapsed.TotalMilliseconds );

                return new( pixels, frame.Verified, null, Backend: frame.Backend, Output: frame.Output );
            }
        }
    }
}

file static class LocalNames
{
    internal const string RasterDone = "raster_done";

    internal const string RasterStart = "raster_start";
}
