namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>
/// The timing of an eased turn toward a target, as the toolbar's fade and a chrome dodge make one: animating while a frame is due, and done,
/// or snapped, with none. Its frames are absolute deadlines, 16 ms steps from its start and its last at its end, that hold until a tick takes
/// them, as <see cref="FrameSchedule"/> explains. It eases out, cubically; its owner keeps the values it turns between, and the duration,
/// which depends on where it turns.
/// </summary>
internal sealed class Tween( InteractionClock clock )
{
    private long _start;

    /// <summary>The next frame while animating; none once done, snapped or stopped.</summary>
    internal long? Due { get; private set; }

    /// <summary>Starts again at <paramref name="now"/>, its first frame 16 ms on; snapped, it has reached its target and wants no frame.</summary>
    internal void Turn( long now, bool snapped )
    {
        _start = now;
        Due = snapped ? null : clock.After( now, TimeSpan.FromMilliseconds( FrameSchedule.FrameMs ) );
    }

    /// <summary>Wants no more frames, as a snap, a rest or a hold, which leave nothing to ease.</summary>
    internal void Stop( ) => Due = null;

    /// <summary>A tick that reaches the due frame asks for the next one, on the 16 ms steps from the start, or after the last, none.</summary>
    internal void Tick( long now, TimeSpan duration )
    {
        if ( Due is not { } due || now < due )
        {
            return;
        }

        var elapsed = clock.Elapsed( _start, now ).TotalMilliseconds;

        var total = duration.TotalMilliseconds;
        Due = elapsed < total ? clock.After( _start, TimeSpan.FromMilliseconds( FrameSchedule.NextFrame( elapsed, total ) ) ) : null;
    }

    /// <summary>How far the turn has eased at <paramref name="now"/>, from 0 toward 1; none once <paramref name="duration"/> has passed.</summary>
    internal float? Eased( long now, TimeSpan duration )
    {
        var progress = clock.Elapsed( _start, now ) / duration;
        if ( progress >= 1 )
        {
            return null;
        }

        return 1 - MathF.Pow( 1 - ( float ) Math.Max( 0, progress ), 3 );
    }
}
