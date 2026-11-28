using System.Text;
using Avalonia.Media.TextFormatting.Unicode;

namespace SharpMarker.Rendering.Bidi;

/// <summary>Paragraph levels in UTF-16 coordinates; line breaking never resolves a paragraph again.</summary>
internal sealed record BidiParagraph( sbyte BaseLevel, sbyte[] Levels )
{
    private const sbyte AutomaticDirection = 2;

    internal static BidiParagraph? Resolve( string text, sbyte paragraphEmbeddingLevel = AutomaticDirection )
    {
        if ( paragraphEmbeddingLevel == AutomaticDirection && !NeedsResolution( text ) )
        {
            return null;
        }

        var runes = text
            .EnumerateRunes( )
            .ToArray( );
        var classes = new BidiClass[runes.Length];
        var brackets = new BidiPairedBracketType[runes.Length];
        var pairs = new int[runes.Length];
        for ( var index = 0; index < runes.Length; index++ )
        {
            var point = new Codepoint( ( uint ) runes[index].Value );
            classes[index] = point.BiDiClass;
            brackets[index] = point.PairedBracketType;
            if ( point.PairedBracketType == BidiPairedBracketType.Open )
            {
                point.TryGetPairedBracket( out var paired );
                pairs[index] = ( int ) Codepoint.GetCanonicalType( paired ).Value;
            }
            else if ( point.PairedBracketType == BidiPairedBracketType.Close )
            {
                pairs[index] = ( int ) Codepoint.GetCanonicalType( point ).Value;
            }
        }

        var algorithm = new BidiAlgorithm( );
        algorithm.Process( classes, brackets, pairs, paragraphEmbeddingLevel, null, null, null, null );
        var levels = new sbyte[text.Length];
        var offset = 0;
        for ( var index = 0; index < runes.Length; index++ )
        {
            levels
                .AsSpan( offset, runes[index].Utf16SequenceLength )
                .Fill( algorithm.ResolvedLevels[index] );
            offset += runes[index].Utf16SequenceLength;
        }

        return new( ( sbyte ) algorithm.ResolvedParagraphEmbeddingLevel, levels );
    }

    private static bool NeedsResolution( string text )
    {
        foreach ( var rune in text.EnumerateRunes( ) )
        {
            var kind = new Codepoint( ( uint ) rune.Value ).BiDiClass;
            if ( kind is BidiClass.RightToLeft or BidiClass.ArabicLetter or BidiClass.ArabicNumber or
                BidiClass.LeftToRightEmbedding or BidiClass.RightToLeftEmbedding or BidiClass.LeftToRightOverride or
                BidiClass.RightToLeftOverride or BidiClass.PopDirectionalFormat or BidiClass.LeftToRightIsolate or
                BidiClass.RightToLeftIsolate or BidiClass.FirstStrongIsolate or BidiClass.PopDirectionalIsolate )
            {
                return true;
            }
        }

        return false;
    }

    internal sbyte[] LineLevels( string text, int start )
    {
        var result = Levels
            .AsSpan( start, text.Length )
            .ToArray( );
        // L1 resets trailing whitespace and formatting controls at every soft line edge.
        for ( var index = text.Length - 1; index >= 0; index-- )
        {
            var kind = new Codepoint( text[index] ).BiDiClass;
            if ( !IsResetAtLineEnd( kind ) )
            {
                break;
            }

            result[index] = BaseLevel;
        }

        return result;
    }

    private static bool IsResetAtLineEnd( BidiClass kind ) => kind is BidiClass.WhiteSpace or BidiClass.BoundaryNeutral or
        BidiClass.LeftToRightEmbedding or BidiClass.RightToLeftEmbedding or BidiClass.LeftToRightOverride or
        BidiClass.RightToLeftOverride or BidiClass.PopDirectionalFormat or BidiClass.LeftToRightIsolate or
        BidiClass.RightToLeftIsolate or BidiClass.FirstStrongIsolate or BidiClass.PopDirectionalIsolate;

    internal static void Reorder<T>( List<T> items, Func<T, sbyte> level )
    {
        if ( items.Count == 0 )
        {
            return;
        }

        var maximum = items.Max( level );
        // L2: reverse every contiguous range from the highest level down to the lowest odd level.
        for ( var current = ( int ) maximum; current >= 1; current-- )
        {
            var index = 0;
            while ( index < items.Count )
            {
                if ( level( items[index] ) < current )
                {
                    index++;

                    continue;
                }

                var start = index++;
                while ( index < items.Count && level( items[index] ) >= current )
                {
                    index++;
                }

                items.Reverse( start, index - start );
            }
        }
    }
}
