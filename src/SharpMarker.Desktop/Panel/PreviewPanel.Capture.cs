using Avalonia.Controls;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewPanel
{
    private readonly StackPanel _captureAccess = new( ) { IsVisible = false };

    internal bool IsCaptureAccessMissing => _session.IsCaptureAccessMissing;

    internal void RetryCapture( ) => _session.RetryScreenCapture( );

    internal void OpenCaptureSettings( ) => _ = _session.OpenCaptureSettingsAsync( );
}
