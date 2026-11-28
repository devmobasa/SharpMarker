namespace SharpMarker.DesktopPreview.Tests;

/// <summary>One-shot timers can fire before their queued owner-thread callbacks are delivered.</summary>
internal sealed class ReadinessTestTime : TimeProvider
{
    private readonly List<Timer> _timers = [];

    private long _milliseconds;

    internal int ActiveTimers => _timers.Count;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp( ) => TimeSpan.FromMilliseconds( _milliseconds ).Ticks;

    public override ITimer CreateTimer( TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period )
    {
        var timer = new Timer( this, callback, state );
        timer.Change( dueTime, period );

        return timer;
    }

    internal void Advance( int milliseconds )
    {
        _milliseconds += milliseconds;
        var ready = _timers
            .Where( timer => timer.Due <= _milliseconds )
            .ToArray( );

        foreach ( var timer in ready )
        {
            timer.Dispose( );
            timer.Fire( );
        }
    }

    internal Action CaptureDeadlineCallback( )
    {
        var timer = _timers.MaxBy( timer => timer.Due );
        if ( timer is null )
        {
            throw new InvalidOperationException( "No readiness deadline is scheduled." );
        }

        return timer.Fire;
    }

    private sealed class Timer( ReadinessTestTime owner, TimerCallback callback, object? state ) : ITimer
    {
        internal long Due { get; private set; }

        public bool Change( TimeSpan dueTime, TimeSpan period )
        {
            if ( period != Timeout.InfiniteTimeSpan )
            {
                throw new ArgumentException( "Readiness uses one-shot timers." );
            }

            owner._timers.Remove( this );
            if ( dueTime != Timeout.InfiniteTimeSpan )
            {
                Due = owner._milliseconds + ( long ) dueTime.TotalMilliseconds;
                owner._timers.Add( this );
            }

            return true;
        }

        internal void Fire( ) => callback( state );

        public void Dispose( ) => owner._timers.Remove( this );

        public ValueTask DisposeAsync( )
        {
            Dispose( );

            return ValueTask.CompletedTask;
        }
    }
}
