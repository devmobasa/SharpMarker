namespace SharpMarker.Config;

/// <summary>The release marker and directory layouts shared by installation and executable discovery.</summary>
public static class ReleasePaths
{
    public const string Marker = ".wayscriber-release";

    public const string LibraryDirectory = "lib";

    public const string ReleasesDirectory = "releases";

    public static bool IsLocalReleaseDirectory( string directory )
    {
        var parent = Directory.GetParent( Path.TrimEndingDirectorySeparator( Path.GetFullPath( directory ) ) );

        return parent is { Name: ReleasesDirectory, Parent: { Name: ProtocolNames.AppId, Parent.Name: LibraryDirectory } };
    }

    public static bool IsPackageDirectory( string directory )
    {
        var folder = new DirectoryInfo( directory );

        return folder is { Name: PathNames.Wayscriber, Parent.Name: LibraryDirectory };
    }
}
