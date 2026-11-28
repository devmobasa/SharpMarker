using SharpMarker.DesktopPreview;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.WindowsProof;

/// <summary>
/// Owns one selected-display acquisition until the consumer returns false, the caller cancels, or capture fails.
/// The producer calls the consumer serially off the UI thread and transfers ownership of each packed frame.
/// </summary>
internal interface IWindowsDisplayFrameSource
{
    Task<WindowsDisplayFramesResult> ReadFramesAsync( PreviewDisplayCaptureTarget target, TimeSpan interval,
        Func<PreviewDisplayCaptureFrame, bool> accept, CancellationToken stop );
}

internal readonly record struct WindowsDisplayFramesResult( long Delivered, long Skipped, WorkerNoticeId? Failure = null );

/// <summary>Admits the first frame in each time interval on the capture clock, retaining its original timestamp.</summary>
internal sealed class WindowsFramePacer( TimeSpan interval )
{
    private TimeSpan? _origin;

    private TimeSpan _last;

    private long _lastSlot = -1;

    internal bool Accept( TimeSpan timestamp )
    {
        if ( timestamp < TimeSpan.Zero || _origin is not null && timestamp <= _last )
        {
            return false;
        }

        _origin ??= timestamp;
        _last = timestamp;
        if ( interval <= TimeSpan.Zero )
        {
            return true;
        }

        var slot = (timestamp - _origin.Value).Ticks / interval.Ticks;
        if ( slot == _lastSlot )
        {
            return false;
        }

        _lastSlot = slot;

        return true;
    }
}
