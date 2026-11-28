namespace SharpMarker.Config;

/// <summary>Finds a desktop entry the way the desktop does: in the user's data home first, then in each XDG data directory.</summary>
public static class DesktopEntries
{
    /// <summary>The XDG default while `XDG_DATA_DIRS` is unset or empty.</summary>
    private const string DefaultDataDirectories = "/usr/local/share/:/usr/share/";

    private const string Applications = "applications";

    private const char Separator = ':';

    /// <summary>
    /// The data directories an `XDG_DATA_DIRS` value names, in order, or the XDG default while it is unset or empty. A relative directory
    /// is ignored, as XDG requires.
    /// </summary>
    public static IReadOnlyList<string> DataDirectories( string? value )
    {
        var directories = string.IsNullOrWhiteSpace( value ) ? DefaultDataDirectories : value;

        return [.. directories.Split( Separator, StringSplitOptions.RemoveEmptyEntries ).Where( Path.IsPathRooted )];
    }

    /// <summary>The user's entry while it exists, else a package's entry of the same name; none when neither exists.</summary>
    public static string? Find( string userEntry, IReadOnlyList<string> dataDirectories )
    {
        if ( File.Exists( userEntry ) )
        {
            return userEntry;
        }

        return FindPackaged( Path.GetFileName( userEntry ), dataDirectories );
    }

    /// <summary>The first entry named <paramref name="name"/> in the data directories, in their order.</summary>
    public static string? FindPackaged( string name, IReadOnlyList<string> dataDirectories )
    {
        foreach ( var directory in dataDirectories )
        {
            var entry = Path.Combine( directory, Applications, name );
            if ( File.Exists( entry ) )
            {
                return entry;
            }
        }

        return null;
    }
}
