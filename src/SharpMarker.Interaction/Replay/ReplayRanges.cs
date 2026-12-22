using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Replay;

/// <summary>A page's replay: its frames, when the step behind each was made, and the frames its marks stand on.</summary>
internal sealed record ReplayTimeline( ImmutableArray<Scene> Frames, ImmutableArray<DateTimeOffset?> Times, int? MarkStart, int? MarkEnd )
{
    /// <summary>The frames a new page starts on, in a replay of a board.</summary>
    internal ImmutableArray<int> PageStarts { get; init; } = [];

    /// <summary>
    /// The frames as the player shows and saves them, with what the final drawing redacts covered in each. The ranges go by <see cref="Frames"/>,
    /// the drawings as they were, as a covered page is never empty.
    /// </summary>
    internal ImmutableArray<Scene> Shown { get; init; } = Frames;
}

/// <summary>What a replay takes from the settings: the pace of a step, how steps are timed, and the lengths its ranges count.</summary>
internal readonly record struct ReplaySettings(
    TimeSpan Step, ReplayPacing Pacing, int LastSteps, int LastMinutes, bool AnimateStrokes, ReplayPageTransition Transition );

/// <summary>What a range covers: the frames from <paramref name="First"/> to <paramref name="Last"/>, both shown.</summary>
internal readonly record struct ReplaySpan( int First, int Last );

/// <summary>Where the ranges fall in a replay. A frame shows the drawing after its step, so a range starts on the frame before its first step.</summary>
internal static class ReplayRanges
{
    /// <summary>A gap this long between two steps is a pause.</summary>
    private const int PauseSeconds = 60;

    /// <summary>Whether the page has anything for a range; the menu leaves out those it has not.</summary>
    internal static bool Has( ReplayRange range, ReplayTimeline timeline ) => range switch
    {
        ReplayRange.LastMinutes => timeline.Times.Any( time => time is not null ),
        ReplayRange.SincePause => LastPause( timeline.Times ) is not null,
        ReplayRange.SinceClear => LastClear( timeline.Frames ) is not null,
        ReplayRange.BetweenMarks => IsMarked( timeline ),
        ReplayRange.Custom => false,
        _ => true
    };

    internal static ReplaySpan Of( ReplayRange range, ReplayTimeline timeline, ReplaySettings settings )
    {
        var last = timeline.Frames.Length - 1;

        return range switch
        {
            ReplayRange.LastSteps => new( Math.Max( 0, last - settings.LastSteps ), last ),
            ReplayRange.LastMinutes => new( Math.Min( StartOfLastMinutes( timeline.Times, settings.LastMinutes ), last - 1 ), last ),
            ReplayRange.SincePause => new( LastPause( timeline.Times ) ?? 0, last ),
            ReplayRange.SinceClear => new( LastClear( timeline.Frames ) ?? 0, last ),
            ReplayRange.BetweenMarks => Marked( timeline ),
            _ => new( 0, last )
        };
    }

    private static bool IsMarked( ReplayTimeline timeline )
    {
        if ( timeline is { MarkStart: null, MarkEnd: null } )
        {
            return false;
        }

        var span = Marked( timeline );

        return span.First < span.Last;
    }

    private static ReplaySpan Marked( ReplayTimeline timeline ) => new( timeline.MarkStart ?? 0, timeline.MarkEnd ?? timeline.Frames.Length - 1 );

    /// <summary>The frame before the last minutes of drawing, counted back from the last step: a page can be replayed days later.</summary>
    private static int StartOfLastMinutes( ImmutableArray<DateTimeOffset?> times, int minutes )
    {
        var latest = times.LastOrDefault( time => time is not null );
        if ( latest is not { } end )
        {
            return 0;
        }

        var earliest = end - TimeSpan.FromMinutes( minutes );
        var first = times.Length - 1;
        while ( first > 0 && times[first] is { } time && time >= earliest )
        {
            first--;
        }

        return first;
    }

    /// <summary>
    /// The frame the last pause ended on, which the next step started from. It stops at the start of the last page, which has no time, as the last minutes do.
    /// </summary>
    private static int? LastPause( ImmutableArray<DateTimeOffset?> times )
    {
        for ( var index = times.Length - 1; index > 1 && times[index] is not null; index-- )
        {
            if ( IsPause( times[index - 1], times[index] ) )
            {
                return index - 1;
            }
        }

        return null;
    }

    private static bool IsPause( DateTimeOffset? before, DateTimeOffset? after ) =>
        before is { } start && after is { } end && end - start >= TimeSpan.FromSeconds( PauseSeconds );

    /// <summary>The last frame its page was cleared on. The first frame of a board's next page is empty too, but nothing cleared it.</summary>
    private static int? LastClear( ImmutableArray<Scene> frames )
    {
        for ( var index = frames.Length - 2; index > 0; index-- )
        {
            if ( frames[index].Shapes.IsEmpty && frames[index - 1].Id == frames[index].Id )
            {
                return index;
            }
        }

        return null;
    }
}

/// <summary>How long each step of a range lasts.</summary>
internal static class ReplaySpeeds
{
    private const int ShortFitSeconds = 10;

    private const int LongFitSeconds = 30;

    /// <summary>Real timing's shortest step, so a quick run of strokes can still be seen.</summary>
    private static readonly TimeSpan ShortestGap = TimeSpan.FromMilliseconds( 100 );

    /// <summary>Real timing's longest step: a long think, or lunch, is not worth watching.</summary>
    private static readonly TimeSpan LongestGap = TimeSpan.FromSeconds( 2 );

    /// <summary>What each step between the kept frames takes; the last kept frame has no step after it.</summary>
    internal static ImmutableArray<TimeSpan> Paces(
        ReplaySpeed speed, ReplaySettings settings, ImmutableArray<DateTimeOffset?> times, ImmutableArray<int> kept )
    {
        var natural = new TimeSpan[kept.Length - 1];
        for ( var index = 0; index < natural.Length; index++ )
        {
            natural[index] = Natural( settings, times[kept[index]], times[kept[index + 1]] );
        }

        var scale = Scale( speed, natural );

        return [.. natural.Select( pace => pace * scale )];
    }

    internal static int FitSeconds( ReplaySpeed speed ) => speed == ReplaySpeed.FitTenSeconds ? ShortFitSeconds : LongFitSeconds;

    /// <summary>A step with no time on one side has only the even pace to go on.</summary>
    private static TimeSpan Natural( ReplaySettings settings, DateTimeOffset? from, DateTimeOffset? to )
    {
        if ( settings.Pacing == ReplayPacing.EvenSteps || from is not { } start || to is not { } end )
        {
            return settings.Step;
        }

        return TimeSpan.FromTicks( Math.Clamp( (end - start).Ticks, ShortestGap.Ticks, LongestGap.Ticks ) );
    }

    private static double Scale( ReplaySpeed speed, TimeSpan[] natural ) => speed switch
    {
        ReplaySpeed.Half => 2,
        ReplaySpeed.Double => 0.5,
        ReplaySpeed.Quadruple => 0.25,
        ReplaySpeed.FitTenSeconds or ReplaySpeed.FitThirtySeconds => FitSeconds( speed ) / natural.Sum( pace => pace.TotalSeconds ),
        _ => 1
    };
}
