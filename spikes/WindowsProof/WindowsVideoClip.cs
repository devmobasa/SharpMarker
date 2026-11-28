using System.Runtime.Versioning;
using SharpMarker.DesktopPreview;
using SharpMarker.Interaction.Operations;
using Windows.Storage.Streams;

namespace SharpMarker.WindowsProof;

internal readonly record struct WindowsVideoClipResult( int Frames, long Skipped, WorkerNoticeId? Failure );

/// <summary>
/// A finite capture-to-encoder proof. The whole clip fits a fixed CPU memory budget and is encoded only after acquisition completes.
/// The caller owns the scratch stream and its disposal. There is no file publication here.
/// </summary>
[SupportedOSPlatform( "windows10.0.19041" )]
internal static class WindowsVideoClip
{
    internal static async Task<WindowsVideoClipResult> EncodeAsync( IWindowsDisplayFrameSource source, PreviewDisplayCaptureTarget target,
        IRandomAccessStream scratch, WindowsVideoFormat format, int frameLimit, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        WindowsVideoEncoder.ValidateFormat( format );
        if ( format.FramesPerSecond > MaximumFrameRate )
        {
            throw new ArgumentOutOfRangeException( nameof( format ), "The clip exceeds the frame rate budget." );
        }

        if ( target.Display.Bounds.Width != format.Width || target.Display.Bounds.Height != format.Height )
        {
            throw new ArgumentException( "The clip format must match the selected display's native size.", nameof( format ) );
        }

        var frameBytes = ( long ) format.Width * format.Height * 4;
        if ( frameLimit <= 0 || frameLimit > MaximumFrames || frameBytes * frameLimit > MaximumBufferBytes )
        {
            throw new ArgumentOutOfRangeException( nameof( frameLimit ), "The clip exceeds the frame or memory budget." );
        }

        if ( !scratch.CanWrite || scratch.Size != 0 || scratch.Position != 0 )
        {
            throw new ArgumentException( "The clip needs an empty writable scratch stream.", nameof( scratch ) );
        }

        var interval = TimeSpan.FromTicks( TimeSpan.TicksPerSecond / format.FramesPerSecond );
        var buffer = new ClipFrames( target, ( int ) frameBytes, frameLimit, interval );
        using var acquisition = CancellationTokenSource.CreateLinkedTokenSource( stop );
        acquisition.CancelAfter( AcquireBudget );
        var token = acquisition.Token;
        WindowsDisplayFramesResult acquired;
        try
        {
            acquired = await source.ReadFramesAsync( target, interval, frame => !token.IsCancellationRequested && buffer.Accept( frame ), token )
                .WaitAsync( token ).ConfigureAwait( false );
        }
        catch ( OperationCanceledException ) when ( !stop.IsCancellationRequested )
        {
            return new( 0, 0, WorkerNoticeId.OperationTimeout );
        }

        stop.ThrowIfCancellationRequested( );
        if ( token.IsCancellationRequested )
        {
            return new( 0, acquired.Skipped, WorkerNoticeId.OperationTimeout );
        }

        var failure = acquired.Failure ?? buffer.Failure;
        if ( failure is not null || buffer.Frames.Count == 0 )
        {
            return new( buffer.Frames.Count, acquired.Skipped, failure ?? WorkerNoticeId.RecordingFinishedEmpty );
        }

        using var encode = CancellationTokenSource.CreateLinkedTokenSource( stop );
        encode.CancelAfter( EncodeBudget );
        await WindowsVideoEncoder.EncodeAsync( scratch, format, buffer.Frames, buffer.Frames[^1].Timestamp + interval, encode.Token )
            .ConfigureAwait( false );

        return new( buffer.Frames.Count, acquired.Skipped, null );
    }

    private sealed class ClipFrames( PreviewDisplayCaptureTarget target, int frameBytes, int frameLimit, TimeSpan interval )
    {
        private bool _finished;

        internal List<WindowsVideoFrame> Frames { get; } = new( frameLimit );

        internal WorkerNoticeId? Failure { get; private set; }

        internal bool Accept( PreviewDisplayCaptureFrame frame )
        {
            if ( _finished )
            {
                return false;
            }

            if ( !target.Matches( frame.Target ) )
            {
                Failure = WorkerNoticeId.CaptureDisplayChanged;
                _finished = true;

                return false;
            }

            var pixels = frame.Pixels;
            var timestamp = frame.CapturedAt;
            if ( pixels.Width != target.Display.Bounds.Width || pixels.Height != target.Display.Bounds.Height || pixels.Bgra.Length != frameBytes ||
                 timestamp < TimeSpan.Zero || timestamp > TimeSpan.MaxValue - interval ||
                 Frames.Count > 0 && timestamp <= Frames[^1].Timestamp )
            {
                Failure = WorkerNoticeId.CaptureFrameUnusable;
                _finished = true;

                return false;
            }

            if ( Frames.Count > 0 && timestamp - Frames[0].Timestamp >= MaximumTimeline )
            {
                _finished = true;

                return false;
            }

            Frames.Add( new( timestamp, pixels ) );
            _finished = Frames.Count >= frameLimit;

            return !_finished;
        }
    }

    private const int MaximumFrames = 120;

    private const int MaximumFrameRate = 120;

    private const long MaximumBufferBytes = 128 * 1024 * 1024;

    private static readonly TimeSpan MaximumTimeline = TimeSpan.FromSeconds( 5 );

    private static readonly TimeSpan AcquireBudget = TimeSpan.FromSeconds( 8 );

    private static readonly TimeSpan EncodeBudget = TimeSpan.FromSeconds( 20 );
}
