namespace SharpMarker.Foundation.Tests;

/// <summary>
/// A clock whose timers never fire on their own. A test delivers a timer's call when it likes, even after the timer was disposed, as a
/// call already on its way would arrive. It can also refuse to make a timer, as a broken clock would.
/// </summary>
internal sealed class HeldTimerClock : TimeProvider
{
    private readonly List<HeldTimer> _timers = [];

    internal bool Refuses { get; set; }

    internal IReadOnlyList<HeldTimer> Timers => _timers;

    public override ITimer CreateTimer( TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period )
    {
        if ( Refuses )
        {
            throw new InvalidOperationException( "This clock makes no timers." );
        }

        var timer = new HeldTimer( callback, state );
        _timers.Add( timer );

        return timer;
    }

    internal sealed class HeldTimer( TimerCallback callback, object? state ) : ITimer
    {
        internal bool Disposed { get; private set; }

        internal void Deliver( ) => callback( state );

        public bool Change( TimeSpan dueTime, TimeSpan period ) => !Disposed;

        public void Dispose( ) => Disposed = true;

        public ValueTask DisposeAsync( )
        {
            Dispose( );

            return ValueTask.CompletedTask;
        }
    }
}
