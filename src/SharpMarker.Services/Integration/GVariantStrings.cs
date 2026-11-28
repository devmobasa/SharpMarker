using System.Text;

namespace SharpMarker.Services.Integration;

/// <summary>The string and string-array subset printed by gsettings; refuses malformed or unexpected values before any write.</summary>
internal static class GVariantStrings
{
    private const string ArrayType = "@as";

    internal static string Quote( string value )
    {
        var escaped = value
            .Replace( "\\", "\\\\", StringComparison.Ordinal )
            .Replace( "'", "\\'", StringComparison.Ordinal );

        return "'" + escaped + "'";
    }

    internal static string List( IEnumerable<string> values ) => "[" + string.Join( ", ", values.Select( Quote ) ) + "]";

    internal static string ParseString( string value )
    {
        value = value.Trim( );
        var index = 0;
        var result = Read( value, ref index );
        if ( index != value.Length )
        {
            throw new IOException( "Invalid gsettings string." );
        }

        return result;
    }

    internal static List<string> ParseList( string value )
    {
        value = value.Trim( );
        if ( value.StartsWith( ArrayType, StringComparison.Ordinal ) )
        {
            value = value[ArrayType.Length..].TrimStart( );
        }

        if ( !value.StartsWith( '[' ) || !value.EndsWith( ']' ) )
        {
            throw new IOException( "Invalid gsettings path list." );
        }

        var result = new List<string>( );
        var index = 1;
        while ( index < value.Length - 1 )
        {
            SkipSpaces( value, ref index );
            if ( index == value.Length - 1 )
            {
                break;
            }

            var path = Read( value, ref index );
            if ( !IsPath( path ) )
            {
                throw new IOException( "Invalid gsettings binding path." );
            }

            result.Add( path );
            SkipSpaces( value, ref index );
            if ( index < value.Length - 1 && value[index++] != ',' )
            {
                throw new IOException( "Invalid gsettings path separator." );
            }
        }

        return result;
    }

    private static bool IsPath( string path ) => path.StartsWith( '/' ) && path.EndsWith( '/' ) &&
        path.All( character => char.IsAsciiLetterOrDigit( character ) || character is '/' or '-' or '_' );

    private static string Read( string value, ref int index )
    {
        if ( index >= value.Length || value[index] is not ('\'' or '"') )
        {
            throw new IOException( "Invalid gsettings string." );
        }

        var quote = value[index++];
        var result = new StringBuilder( );
        while ( index < value.Length )
        {
            var character = value[index++];
            if ( character == quote )
            {
                return result.ToString( );
            }

            if ( character == '\\' && index < value.Length )
            {
                character = value[index++];
            }

            result.Append( character );
        }

        throw new IOException( "Unterminated gsettings string." );
    }

    private static void SkipSpaces( string value, ref int index )
    {
        while ( index < value.Length && char.IsWhiteSpace( value[index] ) )
        {
            index++;
        }
    }
}
