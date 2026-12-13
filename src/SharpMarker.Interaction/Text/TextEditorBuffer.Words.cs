using System.Globalization;
using System.Text;

namespace SharpMarker.Interaction.Text;

internal sealed partial class TextEditorBuffer
{
    private enum WordClass
    {
        Space,
        Word,
        Punctuation,
        Ideograph
    }

    private WordClass Class( int offset )
    {
        if ( offset >= Text.Length )
        {
            return WordClass.Space;
        }

        var rune = Rune.GetRuneAt( Text, offset );
        if ( Rune.IsWhiteSpace( rune ) )
        {
            return WordClass.Space;
        }

        if ( rune.Value is >= 0x3400 and <= 0x9fff
            or >= 0xf900 and <= 0xfaff
            or >= 0x20000 and <= 0x3ffff
            or >= 0x3040 and <= 0x30ff
            or >= 0xff66 and <= 0xff9f
            or >= 0x1b000 and <= 0x1b16f )
        {
            return WordClass.Ideograph;
        }

        var category = Rune.GetUnicodeCategory( rune );

        var word = Rune.IsLetterOrDigit( rune ) ||
                   category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.ConnectorPunctuation;

        return word ? WordClass.Word : WordClass.Punctuation;
    }

    // Previous searches from the beginning for a grapheme boundary. Walking forward once avoids repeating that search for each letter.
    private int RunStart( int end, bool skipSpaces )
    {
        var start = 0;
        var lastWord = 0;
        var previous = WordClass.Space;
        for ( var position = 0; position < end; position = Next( position ) )
        {
            var kind = Class( position );
            if ( kind != previous || kind == WordClass.Ideograph )
            {
                start = position;
                previous = kind;
            }

            if ( kind != WordClass.Space )
            {
                lastWord = start;
            }
        }

        return skipSpaces ? lastWord : start;
    }

    internal int Word( int offset, int direction )
    {
        var current = Boundary( offset );
        if ( direction < 0 )
        {
            return RunStart( current, skipSpaces: true );
        }

        while ( current < Text.Length && Class( current ) == WordClass.Space )
        {
            current = Next( current );
        }

        var kind = Class( current );
        if ( current < Text.Length )
        {
            current = Next( current );
        }

        while ( current < Text.Length && kind != WordClass.Ideograph && Class( current ) == kind )
        {
            current = Next( current );
        }

        return current;
    }

    internal void SelectWord( int offset )
    {
        offset = Boundary( offset );
        if ( offset == Text.Length && offset > 0 )
        {
            offset = Previous( offset );
        }

        var category = Class( offset );
        var end = Next( offset );
        var start = RunStart( end, skipSpaces: false );

        while ( end < Text.Length && category != WordClass.Ideograph && Class( end ) == category )
        {
            end = Next( end );
        }

        Select( start, end );
    }

    internal void SelectParagraph( int offset )
    {
        var start = offset == 0 ? 0 : Text.LastIndexOf( '\n', Math.Min( offset - 1, Text.Length - 1 ) ) + 1;
        var end = Text.IndexOf( '\n', Math.Min( offset, Text.Length ) );
        Select( start, end < 0 ? Text.Length : end );
    }
}
