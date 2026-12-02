using System.Collections.Immutable;

namespace SharpMarker.DesktopPreview;

/// <summary>Desktop logical points: origin at the main display's upper left, Y increasing downwards.</summary>
internal readonly record struct PreviewCaptureBounds( double X, double Y, double Width, double Height );

/// <summary>A display: its id, its bounds on the desktop, its size in device pixels and its rotation in degrees.</summary>
internal sealed record PreviewCaptureDisplay( uint Id, PreviewCaptureBounds Bounds, int PixelWidth, int PixelHeight, double Rotation = 0 );

/// <summary>An onscreen window: its id, the process that owns it, its layer, its opacity and its bounds.</summary>
internal sealed record PreviewCaptureWindow( uint Id, int ProcessId, int Layer, double Alpha, PreviewCaptureBounds Bounds );

/// <summary>The displays, the onscreen windows in front-to-back order and the frontmost app's process, read at one moment.</summary>
internal sealed record PreviewDesktopSnapshot( ImmutableArray<PreviewCaptureDisplay> Displays, ImmutableArray<PreviewCaptureWindow> Windows,
    int FrontmostProcessId );
