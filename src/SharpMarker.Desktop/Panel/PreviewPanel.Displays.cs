using Avalonia.Threading;
using SharpMarker.Config;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewPanel
{
    private readonly IPreviewDisplays _displayHost;

    private readonly IPreviewComposition _composition;

    private readonly PreviewDisplaySelection _displaySelection;

    private bool _refreshingDisplays;

    private bool _placingOverlay;

    private long _displayCaptureRevision;

    private bool _awaitingDrawing;

    private long _showingGeneration;

    private long _committingGeneration;

    private CancellationTokenSource? _showingCancellation;

    internal PreviewDisplay? SelectedDisplay => _screen;

    internal Avalonia.Controls.Window DrawingWindow => _overlay;

    private PreviewDisplayCaptureTarget? ReadDisplayCaptureTarget( )
    {
        if ( _gate.Quitting || !_lifecycle.CanShow || _screen is not { } selected )
        {
            return null;
        }

        return _displayHost.Read( ).Any( selected.HasSameGeometry ) ? new( selected, _displayCaptureRevision ) : null;
    }

    internal string DisplayStatus => _status.Text;

    internal event EventHandler? MonitorDiscoveryChanged;

    internal MonitorDiscovery ReadMonitorDiscovery( ) => _displaySelection.ReadMonitorDiscovery( );

    internal void SelectDisplay( nint id )
    {
        if ( _gate.Quitting )
        {
            return;
        }

        if ( _displaySelection.Choose( id, out var displays ) is not { } selected )
        {
            return;
        }

        if ( selected == _screen )
        {
            _displaySelection.Apply( displays, selected );

            return;
        }

        var visible = _overlay.IsVisible;
        var drawing = _canvas.Drawing || _awaitingDrawing;
        HideOverlay( displayChanged: true );
        _displayCaptureRevision++;
        _screen = selected;
        _displays.SelectedItem = selected;
        _displaySelection.Apply( displays, selected );
        if ( visible )
        {
            ShowOverlay( drawing );
        }

        MonitorDiscoveryChanged?.Invoke( this, EventArgs.Empty );
    }

    internal void RefreshDisplays( ) => RefreshDisplays( resetSelection: false );

    private void RefreshDisplays( bool resetSelection )
    {
        if ( _gate.Quitting )
        {
            return;
        }

        var (displays, selected, topologyChanged) = _displaySelection.Refresh( _screen, resetSelection );
        var selectionChanged = selected != _screen;
        if ( PreviewDisplaySelection.IsSelectedDisplayChanged( _screen, selected ) )
        {
            _displayCaptureRevision++;
            if ( !resetSelection || _overlay.IsVisible || _acquisition is not null || _placingOverlay )
            {
                HideOverlay( displayChanged: true );
            }

            _status.Set( "Selected display changed. Choose Draw to use its current geometry." );
        }

        _screen = selected;
        _displaySelection.Apply( displays, selected );
        _refreshingDisplays = true;
        try
        {
            _displays.ItemsSource = displays;
            _displays.SelectedItem = selected;
        }
        finally
        {
            _refreshingDisplays = false;
        }

        if ( selectionChanged || topologyChanged )
        {
            MonitorDiscoveryChanged?.Invoke( this, EventArgs.Empty );
        }
    }

    private void ReleaseWindowInput( bool preserveTemporaryF6 = false )
    {
        if ( !preserveTemporaryF6 )
        {
            _foregroundReturn.ReleaseTemporaryF6( );
        }

        _canvas.Drawing = false;
        _overlay.ShowActivated = false;
        if ( !_foregroundReturn.Returning )
        {
            _displayHost.SetInput( _overlay, drawing: false, _windowed );
        }
    }

    private void BeginDrawingReadiness( bool defer = false, bool returning = false )
    {
        // Geometry events replace the frame generation but retain the current readiness deadline.
        var continuing = _awaitingDrawing;
        if ( !continuing && returning && _foregroundReturn.RequiresForegroundForReturn && !_foregroundReturn.TryBeginForegroundReturn( ) )
        {
            return;
        }

        _resumeDrawing = true;
        InvalidateShowingFrame( );
        _awaitingDrawing = true;
        _showingCancellation = new( );
        if ( !continuing )
        {
            TraceDrawRequest( );
            _refreshedShowingDisplays = false;
            StartShowingDeadline( );
        }

        ReleaseWindowInput( );
        if ( defer )
        {
            Dispatcher.UIThread.Post( PrepareShowingFrame, DispatcherPriority.Loaded );
        }
        else
        {
            PrepareShowingFrame( );
        }
    }

    private void CancelShowing( )
    {
        _drawTrace = 0;
        _foregroundReturn.CancelReturn( );
        _awaitingDrawing = false;
        _showingAttempt++;
        StopShowingTimers( );
        InvalidateShowingFrame( );
    }

    private void InvalidateShowingFrame( )
    {
        _showingGeneration++;
        _showingCancellation?.Cancel( );
        _showingCancellation?.Dispose( );
        _showingCancellation = null;
        _showingRetry?.Dispose( );
        _showingRetry = null;
    }

    private void PrepareShowingFrame( )
    {
        var generation = _showingGeneration;
        if ( !IsCurrentShowing( generation ) || TryExpireShowing( ) )
        {
            return;
        }

        _placingOverlay = true;
        try
        {
            var valid = TryPlaceShowingWindow( generation );
            if ( !valid && !_refreshedShowingDisplays && IsCurrentShowing( generation ) )
            {
                _refreshedShowingDisplays = true;
                RefreshDisplays( );
                valid = IsCurrentShowing( generation ) && TryPlaceShowingWindow( generation );
            }

            if ( !IsCurrentShowing( generation ) )
            {
                return;
            }

            if ( !valid )
            {
                _status.Set( "Waiting for the selected display and window geometry." );
                ScheduleShowingRetry( generation );

                return;
            }

            _canvas.PrepareShowing( generation );
        }
        finally
        {
            _placingOverlay = false;
        }
    }

    private bool TryPlaceShowingWindow( long generation )
    {
        if ( _screen is not { } screen )
        {
            return false;
        }

        _displayHost.Place( _overlay, screen, _windowed );

        return IsCurrentShowing( generation ) && _displayHost.IsValid( _overlay, screen, _windowed );
    }

    private void OverlayGeometryChanged( )
    {
        _canvas.RequestFrame( );
        if ( _placingOverlay || _gate.Quitting || !_overlay.IsVisible )
        {
            return;
        }

        if ( !_awaitingDrawing )
        {
            if ( _windowed )
            {
                if ( _canvas.Drawing )
                {
                    BeginDrawingReadiness( );
                }
            }
            else if ( _screen is not { } screen || !_displayHost.IsValid( _overlay, screen, _windowed ) )
            {
                HideOverlay( );
            }

            return;
        }

        BeginDrawingReadiness( defer: true );
    }

    private async void ShowingFrameComposed( PreviewFrame frame )
    {
        if ( !IsCurrentShowing( frame.Generation ) || _committingGeneration == frame.Generation )
        {
            return;
        }

        _committingGeneration = frame.Generation;
        var epoch = _lifecycle.Epoch;
        try
        {
            await _composition.RenderedAsync( _canvas )
                .WaitAsync( _showingCancellation!.Token );

            if ( !IsCurrentShowing( frame.Generation ) || TryExpireShowing( ) )
            {
                return;
            }

            if ( !_lifecycle.IsCurrent( epoch ) || !HasCurrentFrameGeometry( frame ) )
            {
                HideOverlay( );

                return;
            }

            var attempt = _drawTrace;
            _awaitingDrawing = false;
            StopShowingTimers( );
            ApplyWindowMode( drawing: true );
            TraceDrawingInputEnabled( attempt );
            StateChanged?.Invoke( );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( IsCurrentShowing( frame.Generation ) )
            {
                HideOverlay( );
                _status.Set( "Drawing could not become ready: " + error.Message );
            }
        }
    }

    private bool IsCurrentShowing( long generation ) =>
        !_gate.Quitting && _awaitingDrawing && _overlay.IsVisible && _lifecycle.CanShow && generation == _showingGeneration;

    private bool HasCurrentFrameGeometry( PreviewFrame frame )
    {
        var displays = _displayHost.ReadPlacement( );
        var current = displays.FirstOrDefault( display => display.Id == _screen?.Id );
        if ( _screen is not { } selected || current is null || !selected.HasSameGeometry( current ) )
        {
            return false;
        }

        if ( frame.Size != _canvas.Bounds.Size || frame.Scale != _overlay.RenderScaling )
        {
            return false;
        }

        return _displayHost.IsValid( _overlay, current, _windowed );
    }
}
