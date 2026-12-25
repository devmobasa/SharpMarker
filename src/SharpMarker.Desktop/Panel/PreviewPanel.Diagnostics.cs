namespace SharpMarker.Desktop;

internal sealed partial class PreviewPanel
{
    internal event Action? WindowsPreviewReportChanged;

    internal Task<string> RenderingBackend => _canvas.BackendRendered;

    private void ShowHostNotice( string text )
    {
        _captureAccess.IsVisible = PreviewPermissionHelper.UpdateInlineControls( _captureAccess, _session, OpenCaptureSettings );
        if ( !_gate.Quitting )
        {
            _status.ShowHostNotice( text );
        }

        StateChanged?.Invoke( );
    }

    private string DescribeDiagnostics( )
    {
        var mode = "Hidden";
        if ( _overlay.IsVisible )
        {
            mode = IsDrawing ? "Draw" : "Pass through / preparing";
        }

        var display = "Selected display: unavailable";
        if ( _overlay.SelectedDisplay is { } selected )
        {
            var label = _overlay.Displays.SupportsPreferredOutput ? PreviewOverlay.DisplayLabel( selected ) : selected.Id.ToString( );
            display = $"Selected display: {label}; bounds {selected.Bounds}; backing scale {selected.BackingScale}";
        }

        return string.Join( Environment.NewLine, _canvas.DescribeRendering( ), $"Mode: {mode}; windowed: {_windowed}", display,
            $"Canvas: {_canvas.Bounds.Size}; window render scale: {_overlay.RenderScaling}" );
    }

    internal string DescribeWindowsPreviewReport( )
    {
        var refresh = _overlay.SelectedDisplay?.OutputName is { } output && _overlay.Displays.ReadRefreshRate( output ) is { } hertz
            ? $"Display refresh: {hertz} Hz ({1000d / hertz:0.00} ms per refresh)"
            : "Display refresh: unavailable";

        return string.Join( Environment.NewLine, PreviewBuild.Identity, DescribeDiagnostics( ), refresh,
            $"Last composed frame: {_metrics.DescribeLastFrame( )}", _session.DescribeDisplayTextRecognition( ) );
    }

    private void UpdateFrameMetrics( PreviewFrameMetrics metrics )
    {
        _metrics.Observe( metrics );
        _autosave.Resume( );
        if ( _overlay.ForegroundReturn.TryRearmTemporaryF6( ) )
        {
            _overlay.RefreshPassthroughNotice( );
        }

        _status.Refresh( );
        WindowsPreviewReportChanged?.Invoke( );
    }
}
