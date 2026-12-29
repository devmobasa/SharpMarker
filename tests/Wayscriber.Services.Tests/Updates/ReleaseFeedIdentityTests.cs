using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using Wayscriber.Services.Updates;

namespace Wayscriber.Services.Tests;

/// <summary>
/// The update check's default feed follows the release page that every package of this build names, and that page pairs with the
/// version the build reports: before 1.0.0, this project's own page; from 1.0.0, Wayscriber's, where Wayscriber 0.9 was published.
/// </summary>
public sealed class ReleaseFeedIdentityTests
{
    private const string IdentityFile = "packaging/identity.json";

    private const string SolutionFile = "Wayscriber.slnx";

    private const string BuildProperties = "Directory.Build.props";

    private const string ProductVersionProperty = "WayscriberProductVersion";

    private const string WayscriberFeed = "https://api.github.com/repos/devmobasa/wayscriber/releases/latest";

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void TheDefaultFeedIsTheGitHubFeedOfTheIdentitysReleasePage( )
    {
        var releases = CommittedReleasePage( );
        var page = new Uri( releases );
        var path = page.AbsolutePath.TrimEnd( '/' );
        var separator = path.LastIndexOf( '/' );

        Assert.True( separator > 0 );

        var repository = path[..separator];
        var leaf = path[(separator + 1)..];

        Assert.Equal( "github.com", page.Host );
        Assert.Equal( "releases", leaf );
        Assert.Equal( ReleaseFeedClient.DefaultPage, releases );
        Assert.Equal( ReleaseFeedClient.DefaultUrl, $"https://api.github.com/repos{repository}/releases/latest" );
    }

    [Fact]
    public void TheDefaultFeedPairsWithTheVersionTheExecutablesReport( )
    {
        var major = int.Parse( CommittedVersion( ).Split( '.' )[0], CultureInfo.InvariantCulture );

        if ( major < 1 )
        {
            Assert.NotEqual( WayscriberFeed, ReleaseFeedClient.DefaultUrl );
        }
        else
        {
            Assert.Equal( WayscriberFeed, ReleaseFeedClient.DefaultUrl );
        }
    }

    /// <summary>
    /// The version both executables report, as the build reads it: the committed identity's <c>version</c>, else the unconditional
    /// <c>WayscriberProductVersion</c> in <c>Directory.Build.props</c>.
    /// </summary>
    private static string CommittedVersion( )
    {
        using var identity = JsonDocument.Parse( File.ReadAllText( Path.Combine( RepositoryRoot( ), IdentityFile ) ) );
        if ( identity.RootElement.TryGetProperty( "version", out var version ) && version.GetString( ) is { } named )
        {
            return named;
        }

        return XDocument
            .Load( Path.Combine( RepositoryRoot( ), BuildProperties ) )
            .Descendants( ProductVersionProperty )
            .Single( property => property.Attribute( "Condition" ) is null && property.Parent?.Attribute( "Condition" ) is null )
            .Value;
    }

    /// <summary>The release page the committed <c>packaging/identity.json</c> names.</summary>
    internal static string CommittedReleasePage( )
    {
        using var identity = JsonDocument.Parse( File.ReadAllText( Path.Combine( RepositoryRoot( ), IdentityFile ) ) );
        var releases = identity.RootElement
            .GetProperty( "releases" )
            .GetString( );

        if ( releases is null )
        {
            throw new InvalidDataException( IdentityFile + " names no release page." );
        }

        return releases;
    }

    private static string RepositoryRoot( )
    {
        var directory = new DirectoryInfo( AppContext.BaseDirectory );
        while ( directory is not null && !File.Exists( Path.Combine( directory.FullName, SolutionFile ) ) )
        {
            directory = directory.Parent;
        }

        if ( directory is null )
        {
            throw new DirectoryNotFoundException( "Cannot locate the source checkout." );
        }

        return directory.FullName;
    }
}
