using Avalonia.Platform;
using SharpMarker.Hosting;
using SharpMarker.Services.Capture;

namespace SharpMarker.Desktop;

internal sealed record PreviewSessionServices
{
    internal TimeProvider? Time { get; init; }

    internal IPreviewImageClipboard? ImageClipboard { get; init; }

    internal IPreviewShapeClipboard? ShapeClipboard { get; init; }

    internal IPreviewLauncher? Launcher { get; init; }

    internal ImageDecodeSlot? ImageCodec { get; init; }

    internal IPreviewScreenCapture? ScreenCapture { get; init; }

    internal IPreviewScreenRecording? ScreenRecording { get; init; }

    internal IPreviewDisplayCapture? DisplayCapture { get; init; }

    internal IPreviewDisplayTextRecognizer? DisplayTextRecognizer { get; init; }

    internal IPlatformSettings? PlatformSettings { get; init; }

    internal Func<string, string?>? ReadEnvironment { get; init; }

    internal string? LogFolder { get; init; }

    internal CaptureRecents? Recents { get; init; }

    internal string? ReportProfile { get; init; }

    internal PreviewFailures? Failures { get; init; }
}
