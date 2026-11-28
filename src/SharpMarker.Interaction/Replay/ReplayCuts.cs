using System.Collections.Immutable;

namespace SharpMarker.Interaction.Replay;

/// <summary>
/// Sections cut out of a replay. A cut is the span between the two frames it joins, which stay: what lies strictly between them is left out, on screen and
/// in the file. It is an edit of this replay only, so the drawing and its history keep everything.
/// </summary>
internal static class ReplayCuts
{
    /// <summary>The frames a range plays, in order. Its two ends always stay, as they are what the handles say.</summary>
    internal static ImmutableArray<int> Kept( int first, int last, ImmutableArray<ReplaySpan> cuts )
    {
        var kept = ImmutableArray.CreateBuilder<int>( );
        for ( var frame = first; frame <= last; frame++ )
        {
            if ( frame == first || frame == last || At( cuts, frame ) is null )
            {
                kept.Add( frame );
            }
        }

        return kept.ToImmutable( );
    }

    /// <summary>The cut that leaves a frame out, if any.</summary>
    internal static ReplaySpan? At( ImmutableArray<ReplaySpan> cuts, int frame )
    {
        foreach ( var cut in cuts )
        {
            if ( frame > cut.First && frame < cut.Last )
            {
                return cut;
            }
        }

        return null;
    }

    /// <summary>Whether two frames have none between them. Both ends of a cut stay, so such a cut would leave nothing out.</summary>
    internal static bool AreNeighbours( int first, int second ) => Math.Abs( second - first ) < 2;

    /// <summary>The cuts with one more, joined to any it touches.</summary>
    internal static ImmutableArray<ReplaySpan> Add( ImmutableArray<ReplaySpan> cuts, ReplaySpan added )
    {
        var joined = added;
        var others = ImmutableArray.CreateBuilder<ReplaySpan>( );
        foreach ( var cut in cuts )
        {
            if ( cut.First <= joined.Last && joined.First <= cut.Last )
            {
                joined = new( Math.Min( cut.First, joined.First ), Math.Max( cut.Last, joined.Last ) );
            }
            else
            {
                others.Add( cut );
            }
        }

        others.Add( joined );

        return [.. others.OrderBy( cut => cut.First )];
    }
}
