using System.Text;

namespace SharpMarker.Interaction.Find;

/// <summary>Width and whitespace folding is identical for indexed labels and queries; casing remains ordinal.</summary>
internal static class FindTextFold
{
    internal static string Fold( string text )
    {
        var folded = new StringBuilder( text.Length );
        var space = false;
        foreach ( var character in text )
        {
            var value = character;
            if ( value is >= LocalNames.FullWidthAsciiStart and <= LocalNames.FullWidthAsciiEnd )
            {
                value = ( char ) (value - LocalNames.FullWidthAsciiOffset);
            }

            if ( char.IsWhiteSpace( value ) )
            {
                if ( !space )
                {
                    folded.Append( ' ' );
                }

                space = true;
            }
            else
            {
                folded.Append( value );
                space = false;
            }
        }

        return folded.ToString( );
    }
}

file static class LocalNames
{
    internal const char FullWidthAsciiStart = '\uFF01';

    internal const char FullWidthAsciiEnd = '\uFF5E';

    internal const int FullWidthAsciiOffset = 0xFEE0;
}
