using System.Text;

namespace SharpMarker.Config;

/// <summary>
/// The one way a configured or given path becomes a full path, as docs/configuration.md describes. Environment variables written as
/// <c>$NAME</c>, <c>${NAME}</c> or <c>%NAME%</c> expand first, in one pass; then a leading <c>~</c> or <c>~/</c> is the home directory; then
/// what is left resolves against the working directory. A variable that is not set and <c>~user</c> stay as written.
/// </summary>
public static class ConfigPaths
{
    private const char Dollar = '$';

    private const char Percent = '%';

    private const char OpenBrace = '{';

    private const char CloseBrace = '}';

    /// <param name="home">The home directory a leading <c>~</c> stands for; the user profile when omitted.</param>
    /// <param name="requireHome">Refuse a leading <c>~</c> when the home directory is empty, rather than resolve it against the working directory.</param>
    /// <exception cref="ArgumentException">A leading <c>~</c> with no home directory, when <paramref name="requireHome"/> is set.</exception>
    public static string Expand( string path, string? home = null, bool requireHome = false ) =>
        Path.GetFullPath( ExpandText( path, home, requireHome ) );

    /// <summary>
    /// The path with its variables and a leading <c>~</c> expanded, not yet resolved against the working directory: for a caller that places
    /// a relative path beside something else, such as a session copied next to its source.
    /// </summary>
    /// <param name="home">The home directory a leading <c>~</c> stands for; the user profile when omitted.</param>
    /// <param name="requireHome">Refuse a leading <c>~</c> when the home directory is empty, rather than leave it relative.</param>
    public static string ExpandText( string path, string? home = null, bool requireHome = false )
    {
        var expanded = ExpandVariables( path.Trim( ) );
        if ( IsUnderHome( expanded ) )
        {
            expanded = UnderHome( expanded, home ?? Environment.GetFolderPath( Environment.SpecialFolder.UserProfile ), requireHome );
        }

        return expanded;
    }

    private static bool IsUnderHome( string path ) => path == TokenNames.Tilde || path.Length > 1 &&
        path.StartsWith( TokenNames.Tilde, StringComparison.Ordinal ) &&
        (path[1] == Path.DirectorySeparatorChar || path[1] == Path.AltDirectorySeparatorChar);

    /// <summary>What follows the <c>~</c>, as a relative path under the home directory, so <c>~//etc</c> stays there too.</summary>
    private static string UnderHome( string path, string home, bool requireHome )
    {
        if ( requireHome && home.Length == 0 )
        {
            throw new ArgumentException( "Cannot expand '" + path + "' because HOME is not set." );
        }

        var relative = path[TokenNames.Tilde.Length..].TrimStart( Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar );

        return Path.Join( home, relative );
    }

    /// <summary>Each variable reference whose variable is set, replaced by its value; a value is copied as it is, never expanded again.</summary>
    private static string ExpandVariables( string path )
    {
        var expanded = new StringBuilder( path.Length );
        var index = 0;
        while ( index < path.Length )
        {
            var (name, length) = VariableAt( path, index );
            var value = name is null ? null : Environment.GetEnvironmentVariable( name );
            if ( value is null )
            {
                expanded.Append( path[index] );
                index++;

                continue;
            }

            expanded.Append( value );
            index += length;
        }

        return expanded.ToString( );
    }

    /// <summary>The variable referenced at <paramref name="index"/> and how many characters the reference takes, or none.</summary>
    private static (string? Name, int Length) VariableAt( string path, int index ) => path[index] switch
    {
        Dollar when index + 1 < path.Length && path[index + 1] == OpenBrace => Braced( path, index ),
        Dollar => Bare( path, index ),
        Percent => Enclosed( path, index ),
        _ => (null, 0)
    };

    /// <summary><c>${NAME}</c>.</summary>
    private static (string? Name, int Length) Braced( string path, int index )
    {
        var close = path.IndexOf( CloseBrace, index + 2 );
        var name = close < 0 ? "" : path[(index + 2)..close];

        return IsName( name ) ? (name, name.Length + 3) : (null, 0);
    }

    /// <summary><c>$NAME</c>: the longest run of name characters after the sign.</summary>
    private static (string? Name, int Length) Bare( string path, int index )
    {
        var end = index + 1;
        while ( end < path.Length && IsNameCharacter( path[end] ) )
        {
            end++;
        }

        var name = path[(index + 1)..end];

        return IsName( name ) ? (name, name.Length + 1) : (null, 0);
    }

    /// <summary><c>%NAME%</c>, as Windows writes a variable; any text up to the next sign names it.</summary>
    private static (string? Name, int Length) Enclosed( string path, int index )
    {
        var close = path.IndexOf( Percent, index + 1 );
        var name = close < 0 ? "" : path[(index + 1)..close];

        return name.Length > 0 ? (name, name.Length + 2) : (null, 0);
    }

    private static bool IsName( string name ) => name.Length > 0 && !char.IsAsciiDigit( name[0] ) && name.All( IsNameCharacter );

    private static bool IsNameCharacter( char character ) => char.IsAsciiLetterOrDigit( character ) || character == '_';
}
