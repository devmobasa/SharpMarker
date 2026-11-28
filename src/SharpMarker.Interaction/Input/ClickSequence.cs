using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Input;

/// <summary>
/// Clicks in a row, as a double or triple click counts them (state-machine review, interaction editing 6). A press follows the last click
/// when it comes at most the window after it and lands at most the radius from it; where the user's action count is given, also only when it
/// is the very next thing the user did. A drag past the radius from the last click, or forgetting it, starts the row again. Each place that
/// counts clicks keeps its own window and radius, what it counts them on and what a count does there: an object's double click, the text
/// editor's word and paragraph clicks, a board's double click in the boards panel and a freeform polygon's finishing double click.
/// </summary>
internal sealed class ClickSequence( TimeSpan window, float radius )
{
    private Point2 _point;

    private long _time;

    private long _actions;

    /// <summary>How many clicks the row holds so far; none once forgotten.</summary>
    private int _count;

    internal bool Started => _count > 0;

    /// <summary>Whether a press at <paramref name="point"/> and <paramref name="time"/> is the next click in the row.</summary>
    internal bool Follows( Point2 point, long time, InteractionClock clock ) =>
        _count > 0 && (point - _point).Length <= radius && clock.Elapsed( _time, time ) <= window;

    /// <summary>As <see cref="Follows(Point2, long, InteractionClock)"/>, and only when nothing else was done since the last click.</summary>
    internal bool Follows( Point2 point, long time, InteractionClock clock, long actions ) =>
        actions == _actions + 1 && Follows( point, time, clock );

    /// <summary>
    /// Counts a press: the next click in the row, starting again after <paramref name="cycle"/> clicks, or the first of a new row. The press
    /// becomes the click the next one follows.
    /// </summary>
    internal int Press( Point2 point, long time, InteractionClock clock, int cycle )
    {
        var count = Follows( point, time, clock ) ? _count % cycle + 1 : 1;
        Record( point, time, count );

        return count;
    }

    /// <summary>Makes a click the one the next press follows, as the <paramref name="count"/>th in its row.</summary>
    internal void Record( Point2 point, long time, int count = 1, long actions = 0 )
    {
        _point = point;
        _time = time;
        _actions = actions;
        _count = count;
    }

    /// <summary>A drag that leaves the radius around the last click is no click, so the row starts again.</summary>
    internal void Moved( Point2 point )
    {
        if ( _count > 0 && (point - _point).Length >= radius )
        {
            Forget( );
        }
    }

    internal void Forget( ) => _count = 0;
}
