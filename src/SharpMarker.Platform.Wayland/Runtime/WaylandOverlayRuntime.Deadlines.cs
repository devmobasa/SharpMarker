namespace SharpMarker.Platform.Wayland;

public sealed partial class WaylandOverlayRuntime
{
    private PollWait NextPoll( TimeSpan? externalDelay )
    {
        TimeSpan? earliest = null;
        IncludeDelay( ref earliest, _controller.NextDelay( ) );
        IncludeDelay( ref earliest, Toolbar.Surface.NextDelay( ) );
        IncludeDelay( ref earliest, externalDelay );
        IncludeDelay( ref earliest, _capture.NextDelay );
        IncludeDelay( ref earliest, _monitors.Policy.FollowDelay );

        foreach ( var host in _monitors.Hosts )
        {
            IncludeDelay( ref earliest, host.Surface.RemapDelay );
        }

        if ( _seat.Keyboard.RepeatDeadline is { } repeat )
        {
            IncludeDelay( ref earliest, Until( repeat ) );
        }

        if ( CanPaintNow )
        {
            return PollWait.Immediately;
        }

        return _toolbarPresenter.NextPoll( Toolbar, earliest );
    }

    /// <summary>How long until a timestamp deadline, never negative.</summary>
    private TimeSpan Until( long deadline ) => TimeSpan.FromSeconds( Math.Max( 0, deadline - _time.GetTimestamp( ) ) / ( double ) _time.TimestampFrequency );

    internal static void IncludeDelay( ref TimeSpan? earliest, TimeSpan? delay )
    {
        if ( delay is { } next && (earliest is null || next < earliest.Value) )
        {
            earliest = next;
        }
    }
}
