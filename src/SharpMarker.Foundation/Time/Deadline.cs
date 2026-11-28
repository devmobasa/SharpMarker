namespace SharpMarker.Foundation;

/// <summary>
/// A time budget on a caller's token, on an injected clock, so a test drives it by moving the clock. <see cref="HasExpired"/> is true only
/// once this budget has cancelled <see cref="Token"/> and the caller has not cancelled, so a timeout and a cancel are told apart without
/// guessing which token fired. Each budget has its own timer and number: <see cref="Restart"/> replaces both, and a call from an older
/// timer that was already on its way finds its number stale and does nothing. A zero budget ends at once; an infinite one never ends.
/// An ended budget, whoever ended it, stays ended. A budget is as precise as the clock's timers.
/// <para>
/// As with any linked <see cref="CancellationTokenSource"/>: a registration on <see cref="Token"/> must not throw, for an expiry runs on
/// the clock's timer thread; and disposing the deadline from inside a registration, or waiting there for a thread that disposes it, waits
/// for that registration and never returns. A registration may restart the deadline from any thread.
/// </para>
/// </summary>
public sealed class Deadline : IDisposable
{
    /// <summary>The longest finite budget a timer takes: 2^32 - 2 milliseconds.</summary>
    private static readonly TimeSpan LongestBudget = TimeSpan.FromMilliseconds( uint.MaxValue - 1 );

    private readonly Lock _gate = new( );

    private readonly TimeProvider _time;

    private readonly CancellationToken _caller;

    /// <summary>Cancelled when the budget ends. Never disposed: it holds no timer and no registration of its own.</summary>
    private readonly CancellationTokenSource _expiry = new( );

    private readonly CancellationTokenSource _linked;

    private ITimer? _timer;

    private long _budgetNumber;

    private bool _ended;

    private bool _disposed;

    private Deadline( TimeProvider time, CancellationToken caller )
    {
        _time = time;
        _caller = caller;
        _linked = CancellationTokenSource.CreateLinkedTokenSource( caller, _expiry.Token );
    }

    /// <summary>The token that ends when the budget has passed on the clock, or when the caller cancels.</summary>
    public CancellationToken Token => _linked.Token;

    /// <summary>This budget cancelled <see cref="Token"/>, and the caller has not cancelled: a snapshot, read when it is asked.</summary>
    public bool HasExpired => _expiry.IsCancellationRequested && _linked.IsCancellationRequested && !_caller.IsCancellationRequested;

    public static Deadline Start( TimeSpan budget, TimeProvider time, CancellationToken caller )
    {
        ArgumentNullException.ThrowIfNull( time );
        RefuseUnusableBudget( budget );

        var deadline = new Deadline( time, caller );
        using var guard = new FailureGuard<Deadline>( deadline );
        deadline.Restart( budget );
        guard.Keep( );

        return deadline;
    }

    /// <summary>
    /// Starts a new budget from now, as a process that reports progress earns. A budget the timer cannot take, or a clock that cannot make
    /// its timer, leaves the current budget as it was. An ended or disposed deadline, or one whose token the caller already ended, is left
    /// as it is.
    /// </summary>
    public void Restart( TimeSpan budget )
    {
        RefuseUnusableBudget( budget );

        ITimer? replaced;
        var endsNow = budget == TimeSpan.Zero;
        lock ( _gate )
        {
            if ( _disposed || _ended || _linked.IsCancellationRequested )
            {
                return;
            }

            // The new timer is made first: if the clock cannot make it, nothing here has changed.
            var number = _budgetNumber + 1;
            var timer = TimerFor( budget, number );
            replaced = _timer;
            _timer = timer;
            _budgetNumber = number;
            _ended = endsNow;
        }

        replaced?.Dispose( );
        if ( endsNow )
        {
            _expiry.Cancel( );
        }
    }

    public void Dispose( )
    {
        ITimer? timer;
        lock ( _gate )
        {
            if ( _disposed )
            {
                return;
            }

            _disposed = true;
            timer = _timer;
            _timer = null;
        }

        timer?.Dispose( );
        _linked.Dispose( );
    }

    /// <summary>A timer on the clock for budget <paramref name="number"/>, or none for a budget that ends at once or never.</summary>
    private ITimer? TimerFor( TimeSpan budget, long number )
    {
        if ( budget == TimeSpan.Zero || budget == Timeout.InfiniteTimeSpan )
        {
            return null;
        }

        return _time.CreateTimer( static state => (( BudgetTimer ) state!).Elapse( ), new BudgetTimer( this, number ), budget, Timeout.InfiniteTimeSpan );
    }

    private static void RefuseUnusableBudget( TimeSpan budget )
    {
        if ( budget == Timeout.InfiniteTimeSpan )
        {
            return;
        }

        ArgumentOutOfRangeException.ThrowIfLessThan( budget, TimeSpan.Zero );
        ArgumentOutOfRangeException.ThrowIfGreaterThan( budget, LongestBudget );
    }

    /// <summary>
    /// A timer's call for budget <paramref name="number"/>: it ends the budget if that is still the current one. The token is cancelled
    /// outside the lock, so a registration on it may use this deadline from any thread.
    /// </summary>
    private void Elapse( long number )
    {
        ITimer? spent;
        lock ( _gate )
        {
            if ( _disposed || _ended || number != _budgetNumber )
            {
                return;
            }

            _ended = true;
            spent = _timer;
            _timer = null;
        }

        // A spent timer is let go at once, so a long-lived clock does not keep the deadline alive through it.
        spent?.Dispose( );
        _expiry.Cancel( );
    }

    /// <summary>What a timer carries: the deadline, and the number of the budget it was made for.</summary>
    private sealed record BudgetTimer( Deadline Deadline, long Number )
    {
        internal void Elapse( ) => Deadline.Elapse( Number );
    }
}
