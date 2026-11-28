using System.Globalization;
using System.Text;

namespace SharpMarker.Interaction.Text;

internal sealed partial class TextEditorBuffer
{
    private int Class( int offset )
    {
        if ( offset >= Text.Length )
        {
            return 0;
        }

        var rune = Rune.GetRuneAt( Text, offset );
        if ( Rune.IsWhiteSpace( rune ) )
        {
            return 0;
        }

        if ( rune.Value is >= 0x3400 and <= 0x9fff
            or >= 0xf900 and <= 0xfaff
            or >= 0x20000 and <= 0x3ffff
            or >= 0x3040 and <= 0x30ff
            or >= 0xff66 and <= 0xff9f
            or >= 0x1b000 and <= 0x1b16f )
        {
            return 3;
        }

        var category = Rune.GetUnicodeCategory( rune );

        return Rune.IsLetterOrDigit( rune ) ||
               category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.ConnectorPunctuation
            ? 1
            : 2;
    }

    internal int Word( int offset, int direction )
    {
        var current = Boundary( offset );
        if ( direction < 0 )
        {
            while ( current > 0 && Class( Previous( current ) ) == 0 )
            {
                current = Previous( current );
            }

            if ( current == 0 )
            {
                return 0;
            }

            var category = Class( Previous( current ) );
            current = Previous( current );
            while ( current > 0 && category != 3 && Class( Previous( current ) ) == category )
            {
                current = Previous( current );
            }

            return current;
        }

        while ( current < Text.Length && Class( current ) == 0 )
        {
            current = Next( current );
        }

        var kind = Class( current );
        if ( current < Text.Length )
        {
            current = Next( current );
        }

        while ( current < Text.Length && kind != 3 && Class( current ) == kind )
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
        var start = offset;
        while ( start > 0 && category != 3 && Class( Previous( start ) ) == category )
        {
            start = Previous( start );
        }

        var end = Next( offset );
        while ( end < Text.Length && category != 3 && Class( end ) == category )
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
