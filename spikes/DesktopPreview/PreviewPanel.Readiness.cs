using System.Diagnostics;
using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewPanel
{
    private readonly TimeProvider _readinessTime;

    private ITimer? _showingDeadline;

    private ITimer? _showingRetry;

    private long _showingAttempt;

    private long _showingStarted;

    private long _nextDrawTrace;

    private long _drawTrace;

    private bool _refreshedShowingDisplays;

    private void StartShowingDeadline( )
    {
        _showingAttempt++;
        _showingStarted = _readinessTime.GetTimestamp( );
        var attempt = _showingAttempt;
        _showingDeadline = _readinessTime.CreateTimer( _ => Dispatcher.UIThread.Post( ( ) =>
        {
            if ( _awaitingDrawing && attempt == _showingAttempt )
            {
                ExpireShowing( );
            }
        } ), null, TimeSpan.FromSeconds( ReadinessLimits.DeadlineSeconds ), Timeout.InfiniteTimeSpan );
    }

    private void TraceDrawRequest( )
    {
        var trace = PreviewFrameEvents.Log;
        if ( _drawTrace == 0 && trace.IsTracingFrames )
        {
            _drawTrace = ++_nextDrawTrace;
            trace.DrawRequested( _drawTrace, Stopwatch.GetTimestamp( ) );
        }
    }

    private void TraceDrawingInputEnabled( long attempt )
    {
        if ( attempt != 0 && attempt == _drawTrace && IsDrawing )
        {
            _drawTrace = 0;
            PreviewFrameEvents.Log.DrawInputEnabled( attempt, Stopwatch.GetTimestamp( ) );
        }
    }

    private void ScheduleShowingRetry( long generation )
    {
        _showingRetry?.Dispose( );
        _showingRetry = _readinessTime.CreateTimer( _ => Dispatcher.UIThread.Post( ( ) =>
        {
            if ( IsCurrentShowing( generation ) )
            {
                PrepareShowingFrame( );
            }
        } ), null, TimeSpan.FromMilliseconds( ReadinessLimits.RetryMilliseconds ), Timeout.InfiniteTimeSpan );
    }

    private bool TryExpireShowing( )
    {
        var elapsed = _readinessTime.GetElapsedTime( _showingStarted );
        if ( elapsed < TimeSpan.FromSeconds( ReadinessLimits.DeadlineSeconds ) )
        {
            return false;
        }

        ExpireShowing( );

        return true;
    }

    private void ExpireShowing( )
    {
        if ( !_foregroundReturn.CheckReturnForeground( ) )
        {
            return;
        }

        HideOverlay( );
        _status.Text = $"Drawing could not become ready within {ReadinessLimits.DeadlineSeconds} second. " +
                       "Ink hidden; choose Draw or use the drawing shortcut to retry.";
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
