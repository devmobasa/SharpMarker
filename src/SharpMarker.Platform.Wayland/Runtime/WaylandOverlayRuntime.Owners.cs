using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Platform.Wayland;

/// <summary>What the runtime gives the collaborators it owns: the capture and the monitors of the showing.</summary>
public sealed partial class WaylandOverlayRuntime
{
    /// <summary>The host that shows the toolbar and takes the keyboard.</summary>
    private OverlayHost Toolbar => _monitors.Toolbar;

    OverlayHost ICaptureOwner.Toolbar => Toolbar;

    IReadOnlyList<OverlayHost> ICaptureOwner.OtherMonitors => _monitors.Mirrors;

    bool ICaptureOwner.Tracing => Tracing;

    void ICaptureOwner.RequestFrame( ) => RequestFrame( );

    void ICaptureOwner.HidePointer( bool hidden ) => _seat.HideCursor( hidden );

    void ICaptureOwner.ReportNotice( PlatformNoticeId notice ) => _controller.ReportPlatformNotice( notice );

    void ICaptureOwner.TraceCapture( string phase, OperationId operation, long presented ) => TraceCapture( phase, operation, presented );

    bool IMonitorPolicyOwner.IsOutputBusy => IsOutputBusy;

    OverlayKeyboard IMonitorSpanOwner.KeyboardMode( ) => KeyboardMode( );

    IWaylandShellAdapter IMonitorSpanOwner.CreateShell( ) => CreateShell( );

    void IMonitorPolicyOwner.Perform( Outcome outcome ) => Perform( outcome );

    void IMonitorSpanOwner.RequestFrame( ) => RequestFrame( );

    void IMonitorSpanOwner.RefreshOutputs( ) => RefreshOutputs( );

    void IMonitorSpanOwner.SynchronizeText( ) => SynchronizeText( );

    void IMonitorSpanOwner.ToolbarFrameAbandoned( ) => _capture.AbandonRestoreWait( );
}
