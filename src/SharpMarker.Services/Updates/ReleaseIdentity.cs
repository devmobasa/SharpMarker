using System.Reflection;

namespace SharpMarker.Services.Updates;

/// <summary>
/// The release page this build was made for and its GitHub release feed. The build embeds the page from the release identity,
/// <c>packaging/identity.json</c> (see <c>Directory.Build.props</c>), so a switch of the identity changes both without a change here.
/// </summary>
public static class ReleaseIdentity
{
    /// <summary>The assembly metadata key the build stores the identity's release page under.</summary>
    public const string ReleasesPageKey = "SharpMarker.ReleasesPage";

    private const string GitHubPages = "https://github.com/";

    private const string ReleasesPath = "/releases";

    private const string GitHubFeeds = "https://api.github.com/repos/";

    private const string LatestRelease = "/releases/latest";

    private const char PathSeparator = '/';

    /// <summary>The identity's release page, such as <c>https://github.com/OWNER/REPO/releases</c>.</summary>
    public static string Page { get; } = EmbeddedPage( );

    /// <summary>The GitHub feed of the newest release on <see cref="Page"/>.</summary>
    public static string Feed { get; } = FeedOf( Page );

    /// <summary>The feed of a GitHub release page: <c>https://github.com/OWNER/REPO/releases</c> gives <c>…/repos/OWNER/REPO/releases/latest</c>.</summary>
    public static string FeedOf( string page )
    {
        if ( !IsGitHubReleasePage( page ) )
        {
            throw new ArgumentException( "A release page must be " + GitHubPages + "OWNER/REPO" + ReleasesPath + ": " + page, nameof( page ) );
        }

        var repository = page[GitHubPages.Length..^ReleasesPath.Length];

        return GitHubFeeds + repository + LatestRelease;
    }

    private static bool IsGitHubReleasePage( string page )
    {
        if ( !page.StartsWith( GitHubPages, StringComparison.Ordinal ) || !page.EndsWith( ReleasesPath, StringComparison.Ordinal ) )
        {
            return false;
        }

        var parts = page[GitHubPages.Length..^ReleasesPath.Length].Split( PathSeparator );

        return parts is [{ Length: > 0 }, { Length: > 0 }];
    }

    private static string EmbeddedPage( )
    {
        var page = typeof( ReleaseIdentity ).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>( )
            .FirstOrDefault( attribute => attribute.Key == ReleasesPageKey )?.Value;

        if ( string.IsNullOrEmpty( page ) )
        {
            throw new InvalidOperationException( "This build embeds no release page under " + ReleasesPageKey + "." );
        }

        return page;
    }
}
