using System.Globalization;

namespace SharpMarker.Interaction.Text;

internal static class TextEdit
{
    internal static string RemoveTail( string text, int count )
    {
        var end = Math.Max( 0, text.Length - Math.Max( 0, count ) );

        return Truncate( text, end );
    }

    internal static string RemoveCodePointTail( string text, int count )
    {
        var end = Math.Max( 0, text.Length - Math.Max( 0, count ) );
        if ( end > 0 && end < text.Length && char.IsHighSurrogate( text[end - 1] ) && char.IsLowSurrogate( text[end] ) )
        {
            end--;
        }

        return text[..end];
    }

    internal static string Truncate( string text, int length )
    {
        if ( text.Length <= length )
        {
            return text;
        }

        var end = 0;
        while ( end < text.Length )
        {
            var next = end + StringInfo.GetNextTextElementLength( text, end );
            if ( next > length )
            {
                break;
            }

            end = next;
        }

        return text[..end];
    }

    internal static string RemoveWord( string text )
    {
        var end = text.Length;
        while ( end > 0 && char.IsWhiteSpace( text[end - 1] ) )
        {
            end--;
        }

        while ( end > 0 && !char.IsWhiteSpace( text[end - 1] ) )
        {
            end--;
        }

        return text[..end];
    }
}
