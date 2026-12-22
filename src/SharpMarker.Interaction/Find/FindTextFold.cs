using System.Text;

namespace SharpMarker.Interaction.Find;

/// <summary>Width, whitespace and accent folding is identical for indexed labels and queries; casing remains ordinal.</summary>
internal static class FindTextFold
{
    internal static string Fold( string text )
    {
        var folded = new StringBuilder( text.Length );
        foreach ( var character in text )
        {
            Append( folded, HalfWidth( character ) );
        }

        return folded.ToString( );
    }

    private static char HalfWidth( char character )
    {
        return character is >= LocalNames.FullWidthAsciiStart and <= LocalNames.FullWidthAsciiEnd
            ? ( char ) (character - LocalNames.FullWidthAsciiOffset)
            : character;
    }

    private static void Append( StringBuilder folded, char character )
    {
        var before = folded.Length > 0 ? folded[^1] : '\0';
        if ( char.IsWhiteSpace( character ) )
        {
            if ( before != ' ' )
            {
                folded.Append( ' ' );
            }
        }
        else if ( FindLetters.Joined( before, character ) is { } joined )
        {
            folded[^1] = joined;
        }
        else
        {
            folded.Append( FindLetters.WithoutAccents( character ) );
        }
    }
}

file static class LocalNames
{
    internal const char FullWidthAsciiStart = '\uFF01';

    internal const char FullWidthAsciiEnd = '\uFF5E';

    internal const int FullWidthAsciiOffset = 0xFEE0;
}
