using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// The screen recording the session drives: one take at a time, kept privately until it is finished, abandoned or discarded. The Mac
/// preview composes ScreenCaptureKit's; a build without one passes none, and recording answers that capture is unavailable.
/// </summary>
internal interface IPreviewScreenRecording
{
    /// <summary>Asks for recording access from the UI thread; true when it is granted.</summary>
    bool AuthorizeExplicit( );

    /// <summary>
    /// Starts a take on the display <paramref name="choose"/> picks, offered the remembered one; <paramref name="ended"/> runs if the take
    /// ends by itself.
    /// </summary>
    Task<OperationCompletion<RecordingBegun>> StartAsync( bool remember, Func<uint?, CancellationToken, Task<PreviewCaptureTarget?>> choose, Action ended,
        CancellationToken stop );

    /// <summary>Publishes the take, or a recovered one, as the capture settings say.</summary>
    Task<OperationCompletion<OperationMessage>> FinishAsync( bool recover, CaptureConfig capture, CancellationToken stop );

    /// <summary>True when an unfinished take is kept and can be recovered.</summary>
    Task<bool> FindAsync( );

    Task DiscardAsync( );

    Task AbandonAsync( );

    Task ShutdownAsync( );
}
