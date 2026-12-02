namespace SharpMarker.DesktopPreview.Tests;

/// <summary>
/// One-shot timers can fire before their queued owner-thread callbacks are delivered. Timers are created, changed and disposed from
/// the owner thread and from workers, so the list of scheduled timers is only touched under a lock; callbacks run outside it.
/// </summary>
internal sealed class ReadinessTestTime : TimeProvider
{
    private readonly Lock _gate = new( );

    private readonly List<Timer> _timers = [];

    private long _milliseconds;

    internal int ActiveTimers
    {
        get
        {
            lock ( _gate )
            {
                return _timers.Count;
            }
        }
    }

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp( ) => TimeSpan.FromMilliseconds( Interlocked.Read( ref _milliseconds ) ).Ticks;

    public override ITimer CreateTimer( TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period )
    {
        var timer = new Timer( this, callback, state );
        timer.Change( dueTime, period );

        return timer;
    }

    internal void Advance( int milliseconds )
    {
        var ready = AdvanceAndCollectDueTimers( milliseconds );

        foreach ( var timer in ready )
        {
            timer.Dispose( );
            timer.Fire( );
        }
    }

    internal Action CaptureDeadlineCallback( )
    {
        lock ( _gate )
        {
            var timer = _timers.MaxBy( timer => timer.Due );
            if ( timer is null )
            {
                throw new InvalidOperationException( "No readiness deadline is scheduled." );
            }

            return timer.Fire;
        }
    }

    /// <summary>Moves the clock on and returns the timers now due, in the order they were scheduled.</summary>
    private Timer[] AdvanceAndCollectDueTimers( int milliseconds )
    {
        lock ( _gate )
        {
            _milliseconds += milliseconds;

            return _timers
                .Where( timer => timer.Due <= _milliseconds )
                .ToArray( );
        }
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

            lock ( owner._gate )
            {
                owner._timers.Remove( this );
                if ( dueTime != Timeout.InfiniteTimeSpan )
                {
                    Due = owner._milliseconds + ( long ) dueTime.TotalMilliseconds;
                    owner._timers.Add( this );
                }
            }

            return true;
        }

        internal void Fire( ) => callback( state );

        public void Dispose( )
        {
            lock ( owner._gate )
            {
                owner._timers.Remove( this );
            }
        }

        public ValueTask DisposeAsync( )
        {
            Dispose( );

            return ValueTask.CompletedTask;
        }
    }
}
