using System.Text;

namespace SharpMarker.Domain.Kinds;

/// <summary>Generated names are literal inline text; authored page bodies keep their own Markdown.</summary>
public static class MarkdownHeading
{
    private const string Escapes = "\\[]*_`<>&~#";

    public static string Escape( string name )
    {
        var escaped = new StringBuilder( name.Length );
        foreach ( var character in name )
        {
            if ( Escapes.Contains( character ) )
            {
                escaped.Append( '\\' );
            }

            escaped.Append( character );
        }

        return escaped.ToString( );
    }
}
