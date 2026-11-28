using System.Net;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Services.Updates;

/// <summary>Fetches bounded release metadata only. No credentials, cookies, redirects or identifying headers are sent.</summary>
public sealed class ReleaseFeedClient( HttpClient http )
{
    /// <summary>The GitHub release feed of the release page the build embeds from <c>packaging/identity.json</c>.</summary>
    public static string DefaultUrl => ReleaseIdentity.Feed;

    /// <summary>The release page the build embeds from <c>packaging/identity.json</c>, offered when the feed names no page of its own.</summary>
    public static string DefaultPage => ReleaseIdentity.Page;

    private const string HttpsScheme = "https";

    private const string GitHubApiHost = "api.github.com";

    private const string GitHubHost = "github.com";

    private const int MaximumResponseBytes = 64 * 1024;

    private const int TimeoutSeconds = 5;

    /// <summary>The caller owns this client. It carries no persistent cookie or authentication state.</summary>
    public static HttpClient CreateHttpClient( ) => new( new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseDefaultCredentials = false,
        Credentials = null
    } );

    public async Task<UpdateResult> RunAsync( string url, string currentVersion, bool includePreReleases, CancellationToken stop = default )
    {
        if ( !IsPlainHttpsUrl( url, out var endpoint ) )
        {
            return Failure( WorkerNoticeId.ReleaseUrlInvalid );
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( stop );
        deadline.CancelAfter( TimeSpan.FromSeconds( TimeoutSeconds ) );
        try
        {
            using var request = new HttpRequestMessage( HttpMethod.Get, endpoint );
            request.Headers.UserAgent.ParseAdd( BuildInfo.ProductName );
            request.Headers.Accept.ParseAdd( "application/json" );
            using var response = await http
                .SendAsync( request, HttpCompletionOption.ResponseHeadersRead, deadline.Token )
                .ConfigureAwait( false );

            if ( response.StatusCode != HttpStatusCode.OK )
            {
                return Failure( new ReleaseHttpFailedNotice( ( int ) response.StatusCode ) );
            }

            var bytes = await ReadBody( response.Content, deadline.Token )
                .ConfigureAwait( false );

            var document = JsonSerializer.Deserialize( bytes, ReleaseJson.Default.ReleaseDocument );
            if ( document is null )
            {
                return Failure( WorkerNoticeId.ReleaseDocumentEmpty );
            }

            return Compare( document, endpoint!, currentVersion, includePreReleases );
        }
        catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
        {
            throw;
        }
        catch ( Exception error ) when ( error is HttpRequestException or IOException or JsonException or OperationCanceledException )
        {
            return Failure( WorkerNoticeId.ReleaseFeedUnreadable );
        }
    }

    private static async Task<byte[]> ReadBody( HttpContent content, CancellationToken stop )
    {
        using var stream = await content
            .ReadAsStreamAsync( stop )
            .ConfigureAwait( false );

        var bytes = new byte[MaximumResponseBytes + 1];
        var read = 0;
        while ( read < bytes.Length )
        {
            var count = await stream
                .ReadAsync( bytes.AsMemory( read ), stop )
                .ConfigureAwait( false );

            if ( count == 0 )
            {
                return bytes[..read];
            }

            read += count;
        }

        throw new IOException( "Release metadata exceeds its size limit." );
    }

    private static UpdateResult Compare( ReleaseDocument document, Uri endpoint, string currentVersion, bool includePreReleases )
    {
        var candidate = ReleaseVersion.Parse( document.Tag ?? document.Version ?? "" );
        var current = ReleaseVersion.Parse( currentVersion );
        if ( candidate is null || current is null )
        {
            return Failure( WorkerNoticeId.ReleaseVersionInvalid );
        }

        if ( document.Draft || (!includePreReleases && (document.PreRelease || candidate.PreRelease is not null)) )
        {
            return new( WorkerNoticeId.ReleaseNoneEligible );
        }

        if ( candidate.CompareTo( current ) <= 0 )
        {
            return new( new UpdateCurrentNotice( current.Identity ) );
        }

        var page = ReleasePage( document.HtmlUrl ?? document.NotesUrl, endpoint );

        return new( new ReleaseAvailableNotice( candidate.Identity, current.Identity, page ),
            UpdateCheckRecord.ReleasePrefix + candidate.Identity );
    }

    private static string ReleasePage( string? candidate, Uri endpoint )
    {
        var host = endpoint.Host == GitHubApiHost ? GitHubHost : endpoint.Host;
        if ( candidate is not null && IsPlainHttpsUrl( candidate, out var page ) && page!.Host == host && page.Port == endpoint.Port )
        {
            return page.AbsoluteUri;
        }

        return endpoint.Host == GitHubApiHost ? DefaultPage : endpoint.GetLeftPart( UriPartial.Authority );
    }

    private static bool IsPlainHttpsUrl( string value, out Uri? uri ) => Uri.TryCreate( value, UriKind.Absolute, out uri ) &&
        uri is { Scheme: HttpsScheme, UserInfo.Length: 0, Query.Length: 0, Fragment.Length: 0 } && !value.Any( char.IsControl );

    private static UpdateResult Failure( WorkerNotice reason ) => new( new UpdateSkippedNotice( reason ), Failed: true );
}
