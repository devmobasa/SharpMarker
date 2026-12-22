using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Boards;

/// <summary>
/// When the board peek shows and how it slides in. The strip starts before a press stops counting as a tap, so that holding the key answers
/// soon, and the slide is short.
/// </summary>
internal sealed partial class BoardPeekSurface
{
    /// <summary>A key let go sooner is a tap, also when the strip has begun to show, unless a card was chosen on it.</summary>
    private static readonly TimeSpan ShortestTapLimit = TimeSpan.FromMilliseconds( 250 );

    /// <summary>How long the strip takes to slide in, easing out.</summary>
    internal const double SlideMs = 120;

    /// <summary>The step between the slide's frames: it is short and moves far, so on a fast screen the usual step would show as jumps.</summary>
    private const double SlideFrameMs = 8;

    /// <summary>The strip's slide, from when it began to show; none while the key is held for less than the configured wait.</summary>
    private FrameSchedule? _slide;

    /// <summary>The strip appeared at rest, or snapped there, with reduced motion; it stays at rest if motion comes back.</summary>
    private bool _snapped;

    /// <summary>Until when a key let go is a tap: with a longer wait configured, for as long as the strip has not begun to show.</summary>
    private long TapEnds => _app.Clock.After( _opened, _app.PeekDelay > ShortestTapLimit ? _app.PeekDelay : ShortestTapLimit );

    /// <summary>How far down the strip has slid, from 0 above the output to 1 at rest; at rest at once with reduced motion.</summary>
    private float Slid( long now )
    {
        if ( _slide is not { } slide )
        {
            return 0;
        }

        if ( _snapped || _app.MotionReduced )
        {
            return 1;
        }

        var progress = Math.Clamp( slide.Elapsed( now ) / SlideMs, 0, 1 );

        return 1 - MathF.Pow( 1 - ( float ) progress, 3 );
    }

    /// <summary>How far the strip is drawn above where it rests, while it slides in.</summary>
    private float Lift => (1 - Slid( _app.Clock.Timestamp )) * (Layout.Bounds.Bottom + 1);

    private Rect2 Drawn( Rect2 bounds )
    {
        var lift = Lift;

        return lift == 0 ? bounds : new( bounds.Left, bounds.Top - lift, bounds.Right, bounds.Bottom - lift );
    }

    /// <summary>The strip shows once the key has been held long enough, and slides in on frames due from then.</summary>
    private Outcome Tick( long now )
    {
        if ( !Showing && now >= _app.Clock.After( _opened, _app.PeekDelay ) )
        {
            BeginShowing( now );

            return Outcome.Consumed;
        }

        if ( _slide is { } slide && slide.Reached( now ) )
        {
            var elapsed = slide.Elapsed( now );
            _snapped |= _app.MotionReduced;
            slide.WakeAt( elapsed < SlideMs && !_snapped ? FrameSchedule.NextFrame( elapsed, SlideMs, SlideFrameMs ) : null );

            return Outcome.Consumed;
        }

        return Outcome.Ignored;
    }

    private void BeginShowing( long now )
    {
        _slide = new( _app.Clock, now, SlideFrameMs );
        _snapped = _app.MotionReduced;
    }
}
