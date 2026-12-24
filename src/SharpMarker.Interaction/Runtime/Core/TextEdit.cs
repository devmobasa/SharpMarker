using System.Globalization;

namespace SharpMarker.Interaction.Runtime.Core;

internal static class TextEdit
{
    internal static string RemoveTail( string text, int count )
    {
        var end = Math.Max( 0, text.Length - Math.Max( 0, count ) );

        return Truncate( text, end );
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
}
