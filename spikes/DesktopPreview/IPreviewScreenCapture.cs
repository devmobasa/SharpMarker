using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Capture;
using ConfigTokens = SharpMarker.Config.TokenNames;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// The screen capture the session drives: area screenshots, background freezes, the eyedropper, the window picker and annotated exports
/// of the live desktop. The Mac preview composes ScreenCaptureKit's; a build without one passes none, and those paths answer that
/// capture is unavailable.
/// </summary>
internal interface IPreviewScreenCapture
{
    bool HasAccess { get; }

    /// <summary>Asks for capture access from the UI thread; true when it is granted.</summary>
    bool AuthorizeBackgroundCapture( );

    /// <summary>Remembers the external window in front before Draw activates the overlay. No permission prompt or pixel acquisition.</summary>
    void RememberActiveWindow( );

    /// <summary>The displays and windows now; null when this capture cannot list them.</summary>
    PreviewDesktopSnapshot? ReadDesktop( );

    /// <summary>One capture batch on the target's display as the desktop lays it out; null when that display no longer matches the target.</summary>
    IPreviewDesktopCapture? CreateDesktop( PreviewCaptureTarget target, Size2 viewport, PreviewDesktopSnapshot? desktop );

    Task<OperationCompletion<OperationMessage>> RunAreaAsync( PreviewCaptureTarget target, CaptureScreen request, PreviewCaptureJob job,
        PreviewCaptureAssets assets, CancellationToken stop );

    Task<PreviewCaptureResult> CaptureBackgroundAsync( PreviewCaptureTarget target, CancellationToken stop );

    Task<OperationCompletion<Rgba>> SampleAsync( PreviewCaptureTarget target, PreviewSampleLocation location, TimeProvider time,
        CancellationToken stop );

    /// <summary>Delivers an encoded screenshot to its file, the clipboard or both, through this capture's own clipboard.</summary>
    Task<OperationCompletion<OperationMessage>> DeliverAsync( byte[] bytes, string sink, CaptureConfig config, CaptureName name, CancellationToken stop );
}

/// <summary>One capture batch on one display layout, with the geometry of the display it was made for.</summary>
internal interface IPreviewDesktopCapture : IDesktopCapture
{
    CaptureGeometry Geometry { get; }
}

/// <summary>What an area screenshot captures from: the session's drawing, view and capture settings when it was asked for.</summary>
internal sealed record PreviewCaptureJob( Session Snapshot, Viewport Viewport, CaptureConfig Config, CaptureName Name, bool Antialiasing, InkColors Colors );

/// <summary>The command that retries a screenshot: the same area, or a full screenshot to the same place.</summary>
internal static class PreviewCaptureRetry
{
    internal static string Command( CaptureScreen request ) => request.Area switch
    {
        CaptureNames.WindowArea => CommandNames.CaptureActiveWindow,
        CaptureNames.MonitorsArea => CommandNames.CaptureAllMonitors,
        _ => SinkCommand( request.Sink )
    };

    private static string SinkCommand( string sink ) => sink switch
    {
        ConfigTokens.Clipboard => CommandNames.CaptureClipboardFull,
        PreviewExportNames.FileSink => CommandNames.CaptureFileFull,
        _ => CommandNames.CaptureFullScreen
    };
}
