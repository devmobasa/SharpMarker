using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.DesktopPreview;

internal interface IPreviewDisplayCapture
{
    bool IsAvailable { get; }

    Task<PreviewDisplayCaptureResult> CaptureAsync( PreviewDisplayCaptureTarget target, CancellationToken stop );
}

internal sealed record PreviewDisplayCaptureTarget( PreviewDisplay Display, long Revision )
{
    internal bool Matches( PreviewDisplayCaptureTarget? other ) => other is not null && Revision == other.Revision && Display.HasSameGeometry( other.Display );
}

/// <summary>Owned, packed pixels paired with the output geometry and monotonic capture timestamp.</summary>
internal sealed record PreviewDisplayCaptureFrame( PreviewDisplayCaptureTarget Target, TimeSpan CapturedAt, RasterPixels Pixels );

internal sealed record PreviewDisplayCaptureResult( PreviewDisplayCaptureFrame? Frame, WorkerNotice? Failure = null );
