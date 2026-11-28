using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;

namespace SharpMarker.Platform.Wayland;

/// <summary>What the overlay's capture asks of the runtime that owns it; every call is on the owner thread.</summary>
internal interface ICaptureOwner
{
    /// <summary>The toolbar's host: the output a capture reads, and the frames it hides, confirms and restores.</summary>
    OverlayHost Toolbar { get; }

    /// <summary>The other monitors taking part, each of which shows its own transparent frame while a capture hides the overlay.</summary>
    IReadOnlyList<OverlayHost> OtherMonitors { get; }

    /// <summary>Whether the opt-in capture measurement records.</summary>
    bool Tracing { get; }

    /// <summary>Every monitor paints again with its next turn.</summary>
    void RequestFrame( );

    /// <summary>Hides the pointer, or shows it again, on every device whose shape the seat can restore.</summary>
    void HidePointer( bool hidden );

    void ReportNotice( PlatformNoticeId notice );

    /// <summary>One step of an acquisition for the capture measurement, on the presentation clock when the compositor names one.</summary>
    void TraceCapture( string phase, OperationId operation, long presented );
}
