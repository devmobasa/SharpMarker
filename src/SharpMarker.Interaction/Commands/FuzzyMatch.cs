using System.Text;
using SharpMarker.Config;

namespace SharpMarker.Interaction.Commands;

/// <summary>
/// The rules that find a caption a query word nearly names: a one-edit typo of one of its words, or the word's scalars in order within
/// a short span that starts a word. Both read text folded to lowercase Unicode scalars, so lengths, gaps and edits count scalars, and
/// both read only a caption's first <see cref="CaptionScalars"/> scalars.
/// </summary>
internal static partial class FuzzyMatch
{
    /// <summary>The fewest scalars a word needs before a typo of it counts.</summary>
    internal const int TypoMinimumScalars = 4;

    internal const int SubsequenceMinimumScalars = 3;

    internal const int SubsequenceMaximumScalars = 32;

    /// <summary>How many scalars of a caption the rules read; a word the cut runs through counts only as a prefix.</summary>
    internal const int CaptionScalars = 128;

    /// <summary>How many scalars a subsequence may span, per scalar of the word, counted from the word start it begins at.</summary>
    internal const int SpanPerScalar = 3;

    /// <summary>The scratch a subsequence needs: two rows as wide as the widest span.</summary>
    internal const int ScratchLength = 2 * SpanPerScalar * SubsequenceMaximumScalars;

    /// <summary>What <see cref="Subsequence"/> answers when the scalars do not appear in order.</summary>
    internal const int NoMatch = -1;

    internal const int FullQuality = 100;

    private const int MatchScore = 16;

    private const int WordStartBonus = 8;

    private const int ConsecutiveBonus = 8;

    /// <summary>The most one scalar can score: a match at a word start that follows the scalar before.</summary>
    private const int BestScalarScore = MatchScore + WordStartBonus + ConsecutiveBonus;

    private const int NoPath = int.MinValue;

    private const int WidestSpan = SpanPerScalar * SubsequenceMaximumScalars;

    /// <summary>
    /// Whether a query word may match fuzzily: one with a CJK scalar already matches mid-phrase by the label rules, and one with
    /// <c>#</c> names a colour.
    /// </summary>
    internal static bool IsEligible( string token )
    {
        if ( token.Contains( LocalNames.Hash, StringComparison.Ordinal ) )
        {
            return false;
        }

        for ( var index = 0; index < token.Length; index++ )
        {
            if ( CjkSearch.IsWordStart( token, index ) )
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The text's first <see cref="CaptionScalars"/> scalars, folded with <see cref="Rune.ToLowerInvariant"/>.</summary>
    internal static FoldedText Fold( string text ) => Fold( text, null );

    /// <param name="text">The text to fold.</param>
    /// <param name="offsets">When given, receives the UTF-16 position in <paramref name="text"/> of each scalar kept.</param>
    internal static FoldedText Fold( string text, List<int>? offsets )
    {
        var scalars = new List<int>( );
        var index = 0;
        while ( index < text.Length && scalars.Count < CaptionScalars )
        {
            Rune.DecodeFromUtf16( text.AsSpan( index ), out var rune, out var consumed );
            scalars.Add( Rune.ToLowerInvariant( rune ).Value );
            offsets?.Add( index );
            index += consumed;
        }

        return new( [.. scalars], IsWordCut( text, index, scalars ) );
    }

    /// <summary>A word runs past the cut when the cut falls between two scalars that are not separators.</summary>
    private static bool IsWordCut( string text, int index, List<int> scalars )
    {
        if ( index >= text.Length || scalars.Count == 0 || IsSeparator( scalars[^1] ) )
        {
            return false;
        }

        Rune.DecodeFromUtf16( text.AsSpan( index ), out var next, out _ );

        return !IsSeparator( next.Value );
    }

    /// <summary>
    /// The first word of <paramref name="caption"/> that <paramref name="token"/> names with one edit: the whole word, or the part of it
    /// typed so far, as long as that part ends in a match or a swap. A word the cut runs through counts only as a part.
    /// </summary>
    /// <param name="token">The query word's folded scalars.</param>
    /// <param name="caption">The caption.</param>
    /// <param name="start">The word's first scalar.</param>
    /// <param name="length">The word's length in scalars.</param>
    internal static bool TryFindTypo( ReadOnlySpan<int> token, FoldedText caption, out int start, out int length )
    {
        start = 0;
        length = 0;
        if ( token.Length < TypoMinimumScalars )
        {
            return false;
        }

        var scalars = caption.Scalars.AsSpan( );
        for ( var at = 0; at < scalars.Length; at++ )
        {
            var end = WordEnd( scalars, at );
            var complete = end < scalars.Length || !caption.WordCut;
            if ( end > at && IsTypoOfWord( token, scalars[at..end], complete ) )
            {
                start = at;
                length = end - at;

                return true;
            }

            at = end;
        }

        return false;
    }

    private static int WordEnd( ReadOnlySpan<int> scalars, int start )
    {
        var end = start;
        while ( end < scalars.Length && !IsSeparator( scalars[end] ) )
        {
            end++;
        }

        return end;
    }

    private static bool IsTypoOfWord( ReadOnlySpan<int> token, ReadOnlySpan<int> word, bool complete )
    {
        if ( token[0] != word[0] )
        {
            return false;
        }

        if ( complete && IsWithinOneEdit( token, word ) )
        {
            return true;
        }

        return IsTypedPart( token, word, complete );
    }

    /// <summary>
    /// The word's first <c>k</c> scalars, for <c>k</c> one less, equal to or one more than the token's length and short of the whole word,
    /// are one edit from the token by an alignment whose last step is a match or a swap of the last two scalars.
    /// </summary>
    private static bool IsTypedPart( ReadOnlySpan<int> token, ReadOnlySpan<int> word, bool complete )
    {
        var n = token.Length;
        var longest = complete ? word.Length - 1 : word.Length;
        for ( var k = n - 1; k <= n + 1; k++ )
        {
            if ( k < 1 || k > longest )
            {
                continue;
            }

            if ( token[n - 1] == word[k - 1] && IsWithinOneEdit( token[..(n - 1)], word[..(k - 1)] ) )
            {
                return true;
            }

            if ( k == n && IsSwappedEnd( token, word[..k] ) )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Equal but for the last two scalars, which are swapped.</summary>
    private static bool IsSwappedEnd( ReadOnlySpan<int> token, ReadOnlySpan<int> part )
    {
        var n = token.Length;

        return token[n - 1] == part[n - 2] && token[n - 2] == part[n - 1] && token[..(n - 2)].SequenceEqual( part[..(n - 2)] );
    }

    /// <summary>The restricted Damerau–Levenshtein distance is at most one: equal, or one substitution, insertion, deletion or swap.</summary>
    internal static bool IsWithinOneEdit( ReadOnlySpan<int> first, ReadOnlySpan<int> second )
    {
        if ( first.Length < second.Length )
        {
            return IsWithinOneEdit( second, first );
        }

        var common = first.CommonPrefixLength( second );
        if ( common == first.Length )
        {
            return true;
        }

        if ( first.Length == second.Length + 1 )
        {
            return first[(common + 1)..].SequenceEqual( second[common..] );
        }

        if ( first.Length != second.Length )
        {
            return false;
        }

        if ( first[(common + 1)..].SequenceEqual( second[(common + 1)..] ) )
        {
            return true;
        }

        return IsSwapAt( first, second, common );
    }

    private static bool IsSwapAt( ReadOnlySpan<int> first, ReadOnlySpan<int> second, int at ) =>
        at + 1 < first.Length && first[at] == second[at + 1] && first[at + 1] == second[at] && first[(at + 2)..].SequenceEqual( second[(at + 2)..] );

    internal static bool IsSeparator( int scalar ) =>
        scalar is LocalNames.Plus or LocalNames.Slash or LocalNames.Hyphen || Rune.IsValid( scalar ) && Rune.IsWhiteSpace( new Rune( scalar ) );

    internal static bool IsWordStart( ReadOnlySpan<int> scalars, int position ) => position == 0 || IsSeparator( scalars[position - 1] );
}

/// <summary>Text folded for the fuzzy rules: its first scalars, lowercased, and whether a word runs on past them.</summary>
internal sealed record FoldedText( int[] Scalars, bool WordCut );

file static class LocalNames
{
    internal const char Hash = '#';

    internal const int Plus = '+';

    internal const int Slash = '/';

    internal const int Hyphen = '-';
}
