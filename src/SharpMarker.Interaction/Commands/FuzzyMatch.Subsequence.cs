using System.Diagnostics;

namespace SharpMarker.Interaction.Commands;

/// <summary>
/// A word's scalars in order within a short span of a caption. The span starts at a word start that the word's first scalar matches and
/// reaches <see cref="SpanPerScalar"/> scalars per scalar of the word. Each scalar scores 16 for its match, 8 more at a word start and 8
/// more right after the scalar before; a gap costs 3, and 1 more for each further scalar it skips. Ties keep the later predecessor, then
/// the earlier end, then the earlier span.
/// </summary>
internal static partial class FuzzyMatch
{
    /// <summary>How well the token's scalars appear in order in the caption, from 0 to <see cref="FullQuality"/>, or <see cref="NoMatch"/>.</summary>
    /// <param name="token">The query word's folded scalars.</param>
    /// <param name="caption">The caption's folded scalars.</param>
    /// <param name="scratch">At least <see cref="ScratchLength"/> cells, reused from call to call.</param>
    internal static int Subsequence( ReadOnlySpan<int> token, ReadOnlySpan<int> caption, Span<int> scratch )
    {
        if ( !IsSubsequenceLength( token ) )
        {
            return NoMatch;
        }

        var best = BestSpan( token, caption, scratch, out _ );

        return best == NoPath ? NoMatch : Quality( best, token.Length );
    }

    /// <summary>The caption position of each of the token's scalars on the path <see cref="Subsequence"/> scores, or false with none.</summary>
    /// <param name="token">The query word's folded scalars.</param>
    /// <param name="caption">The caption's folded scalars.</param>
    /// <param name="positions">As many cells as the token has scalars.</param>
    internal static bool TryTraceSubsequence( ReadOnlySpan<int> token, ReadOnlySpan<int> caption, Span<int> positions )
    {
        if ( !IsSubsequenceLength( token ) )
        {
            return false;
        }

        var best = BestSpan( token, caption, stackalloc int[ScratchLength], out var start );
        if ( best == NoPath )
        {
            return false;
        }

        // The winning span again, keeping every row so that the path can be read back from its end.
        var width = SpanWidth( token, caption, start );
        var cells = new int[token.Length * width];
        ScoreSpan( token, caption, start, width, cells, token.Length, out var end );

        positions[^1] = start + end;
        for ( var i = token.Length - 1; i > 0; i-- )
        {
            end = Predecessor( cells.AsSpan( (i - 1) * width, width ), cells[i * width + end], end, IsWordStart( caption, start + end ) );
            positions[i - 1] = start + end;
        }

        return true;
    }

    private static bool IsSubsequenceLength( ReadOnlySpan<int> token ) => token.Length is >= SubsequenceMinimumScalars and <= SubsequenceMaximumScalars;

    private static int Quality( int score, int scalars ) => Math.Clamp( FullQuality * score / (BestScalarScore * scalars), 0, FullQuality );

    private static int SpanWidth( ReadOnlySpan<int> token, ReadOnlySpan<int> caption, int start ) =>
        Math.Min( SpanPerScalar * token.Length, caption.Length - start );

    /// <summary>The best score over every span, keeping the earliest span of equal score, or <see cref="NoPath"/>.</summary>
    private static int BestSpan( ReadOnlySpan<int> token, ReadOnlySpan<int> caption, Span<int> scratch, out int start )
    {
        var best = NoPath;
        start = 0;
        for ( var at = 0; at < caption.Length; at++ )
        {
            if ( caption[at] != token[0] || !IsWordStart( caption, at ) )
            {
                continue;
            }

            var score = ScoreSpan( token, caption, at, SpanWidth( token, caption, at ), scratch[..ScratchLength], 2, out _ );
            if ( score > best )
            {
                best = score;
                start = at;
            }
        }

        return best;
    }

    /// <summary>
    /// Scores the span of <paramref name="width"/> scalars from <paramref name="start"/>, one row per scalar of the token, and answers the
    /// best score of its last row and where that row's earliest best path ends.
    /// </summary>
    /// <param name="cells">The rows, <paramref name="rows"/> of them, reused in turn: two to score, one per scalar to trace.</param>
    private static int ScoreSpan( ReadOnlySpan<int> token, ReadOnlySpan<int> caption, int start, int width, Span<int> cells, int rows, out int end )
    {
        var stride = cells.Length / rows;
        var first = cells[..width];
        first.Fill( NoPath );
        first[0] = MatchScore + WordStartBonus;

        for ( var i = 1; i < token.Length; i++ )
        {
            var previous = cells.Slice( (i - 1) % rows * stride, width );
            var current = cells.Slice( i % rows * stride, width );
            ScoreRow( token[i], caption, start, previous, current );
        }

        return BestEnd( cells.Slice( (token.Length - 1) % rows * stride, width ), out end );
    }

    /// <summary>Each position that matches <paramref name="scalar"/> extends the best path the previous row ends before it.</summary>
    private static void ScoreRow( int scalar, ReadOnlySpan<int> caption, int start, ReadOnlySpan<int> previous, Span<int> current )
    {
        // The best previous score plus its position, over every position two or more before this one: a gap's predecessor.
        var gapBest = NoPath;
        for ( var x = 0; x < current.Length; x++ )
        {
            if ( x >= 2 && previous[x - 2] != NoPath && previous[x - 2] + x - 2 >= gapBest )
            {
                gapBest = previous[x - 2] + x - 2;
            }

            current[x] = caption[start + x] == scalar ? Extend( previous, x, gapBest, IsWordStart( caption, start + x ) ) : NoPath;
        }
    }

    private static int Extend( ReadOnlySpan<int> previous, int x, int gapBest, bool wordStart )
    {
        var best = NoPath;
        if ( x >= 1 && previous[x - 1] != NoPath )
        {
            best = previous[x - 1] + ConsecutiveBonus;
        }

        // A gap must beat the scalar right before, which is the later predecessor.
        if ( gapBest != NoPath && gapBest - x - 1 > best )
        {
            best = gapBest - x - 1;
        }

        if ( best == NoPath )
        {
            return NoPath;
        }

        return best + MatchScore + (wordStart ? WordStartBonus : 0);
    }

    private static int BestEnd( ReadOnlySpan<int> row, out int end )
    {
        var best = NoPath;
        end = 0;
        for ( var x = 0; x < row.Length; x++ )
        {
            if ( row[x] > best )
            {
                best = row[x];
                end = x;
            }
        }

        return best;
    }

    /// <summary>Where the path ending at <paramref name="x"/> came from: the scalar before when it scores the same, else the latest gap that does.</summary>
    private static int Predecessor( ReadOnlySpan<int> previous, int score, int x, bool wordStart )
    {
        var value = score - MatchScore - (wordStart ? WordStartBonus : 0);
        if ( x >= 1 && previous[x - 1] != NoPath && previous[x - 1] + ConsecutiveBonus == value )
        {
            return x - 1;
        }

        for ( var before = x - 2; before >= 0; before-- )
        {
            if ( previous[before] != NoPath && previous[before] + before - x - 1 == value )
            {
                return before;
            }
        }

        throw new UnreachableException( );
    }
}
