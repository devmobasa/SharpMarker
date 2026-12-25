using System.Diagnostics;
using Avalonia.Threading;

namespace SharpMarker.Desktop;

internal sealed class DrawingReadiness
{
    private readonly PreviewOverlay _overlay;

    private readonly PreviewCanvas _canvas;

    private readonly PreviewLifecycleCoordinator _lifecycle;

    private readonly IPreviewComposition _composition;

    private readonly TimeProvider _time;

    private bool _awaitingDrawing;

    private long _showingGeneration;

    private long _committingGeneration;

    private long _showingAttempt;

    private CancellationTokenSource? _showingCancellation;

    private ITimer? _showingDeadline;

    private ITimer? _showingRetry;

    private long _showingStarted;

    private long _nextDrawTrace;

    private long _drawTrace;

    private bool _refreshedShowingDisplays;

    internal DrawingReadiness( PreviewOverlay overlay, PreviewCanvas canvas, PreviewLifecycleCoordinator lifecycle, IPreviewComposition composition,
        TimeProvider time )
    {
        ArgumentNullException.ThrowIfNull( overlay );
        ArgumentNullException.ThrowIfNull( canvas );
        ArgumentNullException.ThrowIfNull( lifecycle );
        ArgumentNullException.ThrowIfNull( composition );
        ArgumentNullException.ThrowIfNull( time );

        _overlay = overlay;
        _canvas = canvas;
        _lifecycle = lifecycle;
        _composition = composition;
        _time = time;
    }

    internal bool AwaitingDrawing => _awaitingDrawing;

    internal long ShowingAttempt => _showingAttempt;

    internal void Begin( bool defer = false, bool returning = false )
    {
        // Geometry events replace the frame generation but retain the current readiness deadline.
        var continuing = _awaitingDrawing;
        if ( !continuing && returning && _overlay.ForegroundReturn.RequiresForegroundForReturn && !_overlay.ForegroundReturn.TryBeginForegroundReturn( ) )
        {
            return;
        }

        _overlay.MarkResumeDrawing( );
        InvalidateShowingFrame( );
        _awaitingDrawing = true;
        _showingCancellation = new( );
        if ( !continuing )
        {
            TraceDrawRequest( );
            _refreshedShowingDisplays = false;
            StartShowingDeadline( );
        }

        _overlay.ReleaseWindowInput( );
        if ( defer )
        {
            Dispatcher.UIThread.Post( PrepareShowingFrame, DispatcherPriority.Loaded );
        }
        else
        {
            PrepareShowingFrame( );
        }
    }

    internal void Cancel( )
    {
        _drawTrace = 0;
        _overlay.ForegroundReturn.CancelReturn( );
        _awaitingDrawing = false;
        _showingAttempt++;
        StopShowingTimers( );
        InvalidateShowingFrame( );
    }

    internal void TraceDrawRequest( )
    {
        var trace = PreviewFrameEvents.Log;
        if ( _drawTrace == 0 && trace.IsTracingFrames )
        {
            _drawTrace = ++_nextDrawTrace;
            trace.DrawRequested( _drawTrace, Stopwatch.GetTimestamp( ) );
        }
    }

    internal bool IsCurrentShowing( long generation ) =>
        !_overlay.Quitting && _awaitingDrawing && _overlay.IsVisible && _lifecycle.CanShow && generation == _showingGeneration;

    internal async void ShowingFrameComposed( PreviewFrame frame )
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

            if ( !_lifecycle.IsCurrent( epoch ) || !_overlay.HasCurrentFrameGeometry( frame ) )
            {
                _overlay.HideOverlay( );

                return;
            }

            var attempt = _drawTrace;
            _awaitingDrawing = false;
            StopShowingTimers( );
            _overlay.ApplyWindowMode( drawing: true );
            TraceDrawingInputEnabled( attempt );
            _overlay.NotifyStateChanged( );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( IsCurrentShowing( frame.Generation ) )
            {
                _overlay.HideOverlay( );
                _overlay.ReportStatus( "Drawing could not become ready: " + error.Message );
            }
        }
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

        _overlay.PlacingOverlay = true;
        try
        {
            var valid = _overlay.TryPlaceShowingWindow( generation );
            if ( !valid && !_refreshedShowingDisplays && IsCurrentShowing( generation ) )
            {
                _refreshedShowingDisplays = true;
                _overlay.RefreshDisplays( );
                valid = IsCurrentShowing( generation ) && _overlay.TryPlaceShowingWindow( generation );
            }

            if ( !IsCurrentShowing( generation ) )
            {
                return;
            }

            if ( !valid )
            {
                _overlay.ReportStatus( "Waiting for the selected display and window geometry." );
                ScheduleShowingRetry( generation );

                return;
            }

            _canvas.PrepareShowing( generation );
        }
        finally
        {
            _overlay.PlacingOverlay = false;
        }
    }

    private void StartShowingDeadline( )
    {
        _showingAttempt++;
        _showingStarted = _time.GetTimestamp( );
        var attempt = _showingAttempt;
        _showingDeadline = _time.CreateTimer( _ => Dispatcher.UIThread.Post( ( ) =>
        {
            if ( _awaitingDrawing && attempt == _showingAttempt )
            {
                ExpireShowing( );
            }
        } ), null, TimeSpan.FromSeconds( ReadinessLimits.DeadlineSeconds ), Timeout.InfiniteTimeSpan );
    }

    private void TraceDrawingInputEnabled( long attempt )
    {
        if ( attempt != 0 && attempt == _drawTrace && _overlay.IsDrawing )
        {
            _drawTrace = 0;
            PreviewFrameEvents.Log.DrawInputEnabled( attempt, Stopwatch.GetTimestamp( ) );
        }
    }

    private void ScheduleShowingRetry( long generation )
    {
        _showingRetry?.Dispose( );
        _showingRetry = _time.CreateTimer( _ => Dispatcher.UIThread.Post( ( ) =>
        {
            if ( IsCurrentShowing( generation ) )
            {
                PrepareShowingFrame( );
            }
        } ), null, TimeSpan.FromMilliseconds( ReadinessLimits.RetryMilliseconds ), Timeout.InfiniteTimeSpan );
    }

    private bool TryExpireShowing( )
    {
        var elapsed = _time.GetElapsedTime( _showingStarted );
        if ( elapsed < TimeSpan.FromSeconds( ReadinessLimits.DeadlineSeconds ) )
        {
            return false;
        }

        ExpireShowing( );

        return true;
    }

    private void ExpireShowing( )
    {
        if ( !_overlay.ForegroundReturn.CheckReturnForeground( ) )
        {
            return;
        }

        _overlay.HideOverlay( );
        _overlay.ReportStatus( $"Drawing could not become ready within {ReadinessLimits.DeadlineSeconds} second. " +
                               "Ink hidden; choose Draw or use the drawing shortcut to retry." );
    }

    private void StopShowingTimers( )
    {
        _showingDeadline?.Dispose( );
        _showingDeadline = null;
        _showingRetry?.Dispose( );
        _showingRetry = null;
    }

    private static class ReadinessLimits
    {
        internal const int DeadlineSeconds = 1;

        internal const int RetryMilliseconds = 100;
    }
}
