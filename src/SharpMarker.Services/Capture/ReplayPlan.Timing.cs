using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Services.Capture;

public sealed partial record ReplayPlan
{
    /// <summary>Holds the first and last drawings for the seconds the options ask, on top of the steps.</summary>
    private static ImmutableArray<int> Held( List<int> copies, int rate, ReplayFileOptions options )
    {
        copies[0] += options.HoldFirstSeconds * rate;
        copies[^1] = Math.Max( 1, options.HoldLastSeconds * rate );

        return [.. copies];
    }

    /// <summary>
    /// Reads the replay's timeline at the video's rate: each video frame shows the drawing that is up at its moment, so a step shorter than a frame gets
    /// none of its own and a step of any length gets its share. Above the most a file holds, the timeline runs faster. The last drawing always closes it.
    /// </summary>
    private static (ImmutableArray<int> Shown, List<int> Copies) Sampled( ImmutableArray<int> steps, int rate )
    {
        var total = steps.Sum( step => ( long ) step );
        var frames = ( int ) Math.Clamp( total * rate / MillisecondsPerSecond, 1, MostFrames );
        var perFrame = total / ( double ) frames;
        var shown = new List<int>( );
        var copies = new List<int>( );
        var drawing = 0;
        var ends = ( double ) steps[0];
        for ( var frame = 0; frame < frames; frame++ )
        {
            while ( drawing < steps.Length - 1 && frame * perFrame >= ends )
            {
                drawing++;
                ends += steps[drawing];
            }

            Count( shown, copies, drawing );
        }

        shown.Add( steps.Length );
        copies.Add( 1 );

        return ([.. shown], copies);
    }

    private static void Count( List<int> shown, List<int> copies, int drawing )
    {
        if ( shown.Count > 0 && shown[^1] == drawing )
        {
            copies[^1]++;

            return;
        }

        shown.Add( drawing );
        copies.Add( 1 );
    }

    /// <summary>
    /// How much of the view the file keeps. Automatic holds to a side that shares well, and nothing is made bigger. A height such as 720p holds to the shorter
    /// side, as video names sizes: 720p of an upright 1080×1920 screen is 720×1280, not a small 405×720.
    /// </summary>
    private static float ScaleFor( Size2 view, ReplayFormat format, ReplaySize size )
    {
        var shortest = MathF.Min( view.Width, view.Height );

        return size switch
        {
            ReplaySize.Screen => 1,
            ReplaySize.P1080 => MathF.Min( 1, FullHdHeight / shortest ),
            ReplaySize.P720 => MathF.Min( 1, HdHeight / shortest ),
            ReplaySize.P540 => MathF.Min( 1, QuarterHeight / shortest ),
            _ => MathF.Min( 1, LongestSide( format ) / MathF.Max( view.Width, view.Height ) )
        };
    }

    private static int LongestSide( ReplayFormat format ) => format == ReplayFormat.Gif ? LongestGifSide : LongestVideoSide;
}
