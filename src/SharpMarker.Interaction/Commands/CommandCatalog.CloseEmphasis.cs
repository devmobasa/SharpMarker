using System.Globalization;
using System.Text;

namespace SharpMarker.Interaction.Commands;

/// <summary>A close match's row marks, on the label it paints, what the query nearly matched there.</summary>
public sealed partial class CommandCatalog
{
    /// <summary>
    /// Marks where a word with no literal match nearly matches the painted label: the whole word a typo names, or the scalars of a
    /// subsequence. A label the word nearly names only through a hidden caption keeps no marks.
    /// </summary>
    private static bool TryMarkCloseToken( string label, string token, bool[] marked )
    {
        if ( !FuzzyMatch.IsEligible( token ) )
        {
            return false;
        }

        var offsets = new List<int>( );
        var caption = FuzzyMatch.Fold( label, offsets );
        var scalars = FuzzyMatch.Fold( token ).Scalars;
        if ( FuzzyMatch.TryFindTypo( scalars, caption, out var start, out var length ) )
        {
            MarkScalars( label, offsets, start, length, marked );

            return true;
        }

        var positions = new int[scalars.Length];
        if ( !FuzzyMatch.TryTraceSubsequence( scalars, caption.Scalars, positions ) )
        {
            return false;
        }

        foreach ( var position in positions )
        {
            MarkScalars( label, offsets, position, 1, marked );
        }

        return true;
    }

    /// <summary>Marks the label's UTF-16 units for <paramref name="count"/> scalars from <paramref name="first"/>.</summary>
    private static void MarkScalars( string label, List<int> offsets, int first, int count, bool[] marked )
    {
        var from = offsets[first];
        var to = ScalarEnd( label, offsets[first + count - 1] );

        Array.Fill( marked, true, from, to - from );
    }

    /// <summary>
    /// Widens every mark of a close match's row, literal or fuzzy, to whole grapheme clusters, so that no emphasised run splits what is
    /// painted as one character.
    /// </summary>
    private static void WidenToGraphemes( string label, bool[] marked )
    {
        var start = 0;
        while ( start < label.Length )
        {
            var length = StringInfo.GetNextTextElementLength( label, start );
            if ( Array.IndexOf( marked, true, start, length ) >= 0 )
            {
                Array.Fill( marked, true, start, length );
            }

            start += length;
        }
    }

    private static int ScalarEnd( string label, int offset )
    {
        Rune.DecodeFromUtf16( label.AsSpan( offset ), out _, out var consumed );

        return offset + consumed;
    }
}
