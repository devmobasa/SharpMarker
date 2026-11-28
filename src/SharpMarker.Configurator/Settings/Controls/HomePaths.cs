namespace SharpMarker.Configurator;

/// <summary>Paths under the home directory are written as ~/…, which the configuration expands, so a file moves between machines.</summary>
internal static class HomePaths
{
    internal const string Tilde = "~";

    private const char Separator = '/';

    /// <summary>The path with the home directory written as ~; any other path is returned as it is.</summary>
    internal static string Abbreviate( string path, string home )
    {
        var root = home.Replace( Path.DirectorySeparatorChar, Separator ).TrimEnd( Separator );
        var candidate = path.Replace( Path.DirectorySeparatorChar, Separator );
        var comparison = OperatingSystem.IsWindows( ) ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if ( root.Length == 0 )
        {
            return path;
        }

        if ( string.Equals( candidate.TrimEnd( Separator ), root, comparison ) )
        {
            return Tilde;
        }

        return candidate.StartsWith( root + Separator, comparison ) ? Tilde + candidate[root.Length..] : path;
    }

    internal static string Home( ) => Environment.GetFolderPath( Environment.SpecialFolder.UserProfile );
}
