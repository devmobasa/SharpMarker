namespace SharpMarker.TestSupport;

/// <summary>A model clock with optional system time, fault callbacks and manually scheduled one-shot timers.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private const long DefaultTimestamp = 100_000;

    private const long DefaultFrequency = 1000;

    private readonly object _gate = new( );

    private readonly List<Timer> _scheduled = [];

    private readonly long _initialTimestamp;

    private readonly DateTimeOffset _utcOrigin;

    private readonly SystemTime? _systemTime;

    private readonly TimerScheduling _timers;

    private long _timestamp;

    private int _createdTimers;

    internal ManualTimeProvider( long timestamp = DefaultTimestamp, long frequency = DefaultFrequency, DateTimeOffset? utcNow = null,
        SystemTime? systemTime = null, TimerScheduling timers = TimerScheduling.System )
    {
        _initialTimestamp = timestamp;
        _timestamp = timestamp;
        _utcOrigin = utcNow ?? TimeProvider.System.GetUtcNow( );
        _systemTime = systemTime;
        _timers = timers;
        TimestampFrequency = systemTime is { Timestamp: true } ? TimeProvider.System.TimestampFrequency : frequency;
    }

    /// <summary>
    /// A clock that stands still until the test advances it. Work that a real helper does in its own time then has no limit to miss,
    /// however busy the machine is.
    /// </summary>
    internal static ManualTimeProvider Still( ) => new( timers: TimerScheduling.Manual );

    internal long Timestamp
    {
        get => Volatile.Read( ref _timestamp );
        set => Volatile.Write( ref _timestamp, value );
    }

    internal Action? OnStamp { get; set; }

    internal Action? OnUtcNow { get; set; }

    internal int Timers => Volatile.Read( ref _createdTimers );

    /// <summary>How long each armed manual timer still has before it is due, in the order the timers were armed.</summary>
    internal IReadOnlyList<TimeSpan> ArmedTimers( )
    {
        lock ( _gate )
        {
            return _scheduled
                .Where( timer => timer.Due != long.MaxValue )
                .Select( timer => ToDuration( timer.Due - _timestamp ) )
                .ToArray( );
        }
    }

    public override long TimestampFrequency { get; }

    public override long GetTimestamp( )
    {
        OnStamp?.Invoke( );
        if ( _systemTime is { Timestamp: true } system )
        {
            return TimeProvider.System.GetTimestamp( ) * system.Speed;
        }

        return Timestamp;
    }

    public override DateTimeOffset GetUtcNow( )
    {
        OnUtcNow?.Invoke( );
        if ( _systemTime is { UtcNow: true } )
        {
            return TimeProvider.System.GetUtcNow( );
        }

        // UTC follows the manually held timestamp even if GetTimestamp delegates to system time.
        return _utcOrigin.Add( GetElapsedTime( _initialTimestamp, Timestamp ) );
    }

    public override ITimer CreateTimer( TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period )
    {
        Interlocked.Increment( ref _createdTimers );
        if ( _timers == TimerScheduling.System )
        {
            return TimeProvider.System.CreateTimer( callback, state, Scale( dueTime ), Scale( period ) );
        }

        var timer = new Timer( this, callback, state );
        timer.Change( dueTime, period );

        return timer;
    }

    internal void Advance( TimeSpan duration )
    {
        var ticks = ToTimestampTicks( duration );
        if ( _timers == TimerScheduling.System )
        {
            Interlocked.Add( ref _timestamp, ticks );

            return;
        }

        Timer[] ready;
        lock ( _gate )
        {
            _timestamp += ticks;
            ready = _scheduled
                .Where( timer => timer.Due <= _timestamp )
                .ToArray( );

            foreach ( var timer in ready )
            {
                timer.Due = long.MaxValue;
            }
        }

        foreach ( var timer in ready )
        {
            timer.Fire( );
        }
    }

    private long ToTimestampTicks( TimeSpan duration ) => ( long ) (( Int128 ) duration.Ticks * TimestampFrequency / TimeSpan.TicksPerSecond);

    private TimeSpan ToDuration( long timestampTicks ) =>
        TimeSpan.FromTicks( ( long ) (( Int128 ) timestampTicks * TimeSpan.TicksPerSecond / TimestampFrequency) );

    private TimeSpan Scale( TimeSpan duration ) => duration == Timeout.InfiniteTimeSpan ? duration : duration / (_systemTime?.Speed ?? 1);

    internal enum TimerScheduling { System, Manual }

    internal sealed record SystemTime( bool Timestamp = true, bool UtcNow = true, int Speed = 1 );

    private sealed class Timer( ManualTimeProvider owner, TimerCallback callback, object? state ) : ITimer
    {
        internal long Due { get; set; } = long.MaxValue;

        private bool _disposed;

        public bool Change( TimeSpan dueTime, TimeSpan period )
        {
            if ( period != Timeout.InfiniteTimeSpan )
            {
                throw new ArgumentException( "Only one-shot timers are needed" );
            }

            lock ( owner._gate )
            {
                if ( _disposed )
                {
                    return false;
                }

                owner._scheduled.Remove( this );
                if ( dueTime != Timeout.InfiniteTimeSpan )
                {
                    Due = owner._timestamp + owner.ToTimestampTicks( dueTime );
                    owner._scheduled.Add( this );
                }

                return true;
            }
        }

        internal void Fire( )
        {
            if ( !_disposed )
            {
                callback( state );
            }
        }

        public void Dispose( )
        {
            lock ( owner._gate )
            {
                _disposed = true;
                owner._scheduled.Remove( this );
            }
        }

        public ValueTask DisposeAsync( )
        {
            Dispose( );

            return ValueTask.CompletedTask;
        }
    }
}
