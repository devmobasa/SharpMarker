using System.Net;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Services.Updates;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class ReleaseFeedTests : IDisposable
{
    private const string FeedUrl = "https://updates.example/latest.json";

    private const string ReleaseUrl = "https://updates.example/releases/v0.2.0";

    private const string Build = "0.1.0+1111111111111111111111111111111111111111";

    private readonly string _root = Directory.CreateTempSubdirectory( "sm-feed-" ).FullName;

    [Theory]
    [InlineData( """
                 {"tag_name":"v0.2.0","html_url":"https://updates.example/releases/v0.2.0","name":"Release",
                 "published_at":"2026-10-25T00:00:00Z","draft":false,"prerelease":false}
                 """ )]
    [InlineData( "{\"version\":\"0.2.0\",\"released\":\"2026-10-25\",\"notes_url\":\"https://updates.example/releases/v0.2.0\"}" )]
    public async Task BothDocumentShapesAnnounceTheReleaseAndItsPage( string json )
    {
        using var http = Client( json );
        var result = await Run( http );

        Assert.False( result.Failed );
        Assert.Equal( "release:0.2.0", result.Available );
        Assert.Equal( $"Wayscriber 0.2.0 is available (this build is 0.1.0). Release notes: {ReleaseUrl}", result.Feedback.Format( UiText.English ) );
    }

    [Theory]
    [InlineData( "0.1.0", null )]
    [InlineData( "0.0.99", null )]
    [InlineData( "0.1.0+other", null )]
    [InlineData( "0.10.0", "release:0.10.0" )]
    [InlineData( "1.0.0", "release:1.0.0" )]
    public async Task OnlyANumericallyNewerReleaseCounts( string release, string? available )
    {
        using var http = Client( "{\"version\":\"" + release + "\"}" );
        var result = await Run( http );

        Assert.False( result.Failed );
        Assert.Equal( available, result.Available );
    }

    [Theory]
    [InlineData( "0.2.0-rc.1", false, false, false, false )]
    [InlineData( "0.2.0-rc.1", false, false, true, true )]
    [InlineData( "0.2.0", true, false, false, false )]
    [InlineData( "0.2.0", true, false, true, true )]
    [InlineData( "0.2.0", false, true, true, false )]
    public async Task DraftAndPreReleaseFlagsAreRespected( string version, bool preRelease, bool draft, bool optIn, bool announced )
    {
        var json = $$"""
                     {"tag_name":"v{{version}}","prerelease":{{preRelease.ToString( ).ToLowerInvariant( )}},"draft":{{draft.ToString( ).ToLowerInvariant( )}}}
                     """;
        using var http = Client( json );
        var result = await Run( http, optIn );

        Assert.False( result.Failed );
        Assert.Equal( announced, result.Available is not null );
    }

    [Theory]
    [InlineData( "0.2.0-rc.10", "0.2.0-rc.2", true )]
    [InlineData( "0.2.0-rc.2", "0.2.0-rc.10", false )]
    [InlineData( "0.2.0", "0.2.0-rc.10", true )]
    [InlineData( "0.2.0-rc.10", "0.2.0", false )]
    [InlineData( "0.2.0-beta", "0.2.0-9", true )]
    [InlineData( "0.2.0-rc.1", "0.2.0-rc", true )]
    [InlineData( "0.2.0-999999999999999999999999", "0.2.0-99999999999999999999999", true )]
    public async Task PreReleaseOrderingUsesSemanticIdentifiers( string release, string current, bool newer )
    {
        using var http = Client( "{\"version\":\"" + release + "\"}" );
        var result = await new ReleaseFeedClient( http ).RunAsync( FeedUrl, current, true, TestContext.Current.CancellationToken );

        Assert.False( result.Failed );
        Assert.Equal( newer, result.Available is not null );
    }

    [Theory]
    [InlineData( "not JSON" )]
    [InlineData( "null" )]
    [InlineData( "[]" )]
    [InlineData( "{}" )]
    [InlineData( "{\"version\":17}" )]
    [InlineData( "{\"version\":\"0.2\"}" )]
    [InlineData( "{\"version\":\"0.02.0\"}" )]
    [InlineData( "{\"version\":\"0.2.0-01\"}" )]
    [InlineData( "{\"version\":\"0.2.0-\"}" )]
    [InlineData( "{\"version\":\"0.2.0+\"}" )]
    [InlineData( "{\"version\":\"0.2.0\\ninjected\"}" )]
    public async Task MalformedDocumentsNeverProduceANotice( string json )
    {
        using var http = Client( json );
        var result = await Run( http );

        Assert.True( result.Failed );
        Assert.Null( result.Available );
        Assert.DoesNotContain( '\n', result.Feedback.Format( UiText.English ) );
    }

    [Theory]
    [InlineData( 404 )]
    [InlineData( 403 )]
    [InlineData( 302 )]
    [InlineData( 500 )]
    public async Task HttpFailuresAreQuietResults( int status )
    {
        using var http = new HttpClient( new Handler( ( _, _ ) => Task.FromResult( new HttpResponseMessage( ( HttpStatusCode ) status ) ) ) );
        var result = await Run( http );

        Assert.True( result.Failed );
        Assert.Null( result.Available );
        var expected = status.ToString( System.Globalization.CultureInfo.InvariantCulture );
        Assert.Contains( expected, result.Feedback.Format( UiText.English ), StringComparison.Ordinal );
    }

    [Fact( Timeout = 15000 )]
    public async Task TimeoutAndOfflineFailuresDoNotEscape( )
    {
        using var timeout = new HttpClient( new Handler( async ( _, stop ) =>
        {
            await Task.Delay( Timeout.InfiniteTimeSpan, stop );

            return new( HttpStatusCode.OK );
        } ) )
        { Timeout = Timeout.InfiniteTimeSpan };
        using var offline = new HttpClient( new Handler( ( _, _ ) => throw new HttpRequestException( "private connection details" ) ) );

        Assert.True( (await Run( timeout )).Failed );
        var result = await Run( offline );
        Assert.True( result.Failed );
        Assert.DoesNotContain( "private connection details", result.Feedback.Format( UiText.English ), StringComparison.Ordinal );
    }

    /// <summary>
    /// The caller's own cancel goes on as a cancellation; it once came back as an unreadable feed, a failure a caller would report or
    /// record. Only the feed's own time limit is a failure of the feed.
    /// </summary>
    [Fact( Timeout = 15000 )]
    public async Task ACallersCancelIsNoUnreadableFeed( )
    {
        var started = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        using var http = new HttpClient( new Handler( async ( _, stop ) =>
        {
            started.SetResult( );
            await Task.Delay( Timeout.InfiniteTimeSpan, stop );

            return new( HttpStatusCode.OK );
        } ) )
        { Timeout = Timeout.InfiniteTimeSpan };

        using var caller = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var check = new ReleaseFeedClient( http ).RunAsync( FeedUrl, Build, false, caller.Token );
        await started.Task.WaitAsync( TestContext.Current.CancellationToken );

        await caller.CancelAsync( );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => check );
    }

    [Fact]
    public async Task OversizedStreamingResponsesAreCutOff( )
    {
        using var body = new CountingStream( new byte[128 * 1024] );
        using var http = new HttpClient( new Handler( ( _, _ ) => Task.FromResult(
            new HttpResponseMessage( HttpStatusCode.OK ) { Content = new StreamContent( body ) } ) ) );
        var result = await Run( http );

        Assert.True( result.Failed );
        Assert.Null( result.Available );
        Assert.Equal( 64 * 1024 + 1, body.ReadBytes );
    }

    [Theory]
    [InlineData( "http://updates.example/latest.json" )]
    [InlineData( "https://user:secret@updates.example/latest.json" )]
    [InlineData( "https://updates.example/latest.json?user=42" )]
    [InlineData( "https://updates.example/latest.json#part" )]
    public async Task InvalidEndpointsNeverSendARequest( string url )
    {
        using var http = new HttpClient( new Handler( ( _, _ ) => throw new InvalidOperationException( "No request is permitted" ) ) );
        var result = await new ReleaseFeedClient( http ).RunAsync( url, Build, false, TestContext.Current.CancellationToken );

        Assert.True( result.Failed );
    }

    [Fact]
    public async Task RequestsCarryOnlyGenericHeadersAndNoIdentifiers( )
    {
        using var http = new HttpClient( new Handler( ( request, stop ) =>
        {
            Assert.Equal( HttpMethod.Get, request.Method );
            Assert.Equal( ReleaseFeedClient.DefaultUrl, request.RequestUri!.AbsoluteUri );
            Assert.Equal( "Wayscriber", request.Headers.UserAgent.ToString( ) );
            Assert.Equal( "application/json", request.Headers.Accept.ToString( ) );
            Assert.Equal( 2, request.Headers.Count( ) );
            Assert.Null( request.Content );
            Assert.True( stop.CanBeCanceled );

            return Task.FromResult( Response( "{\"version\":\"0.2.0\"}" ) );
        } ) );
        var result = await new ReleaseUpdateCheck( http, Build, new DaemonConfig( ) ).RunAsync( TestContext.Current.CancellationToken );

        Assert.Equal( "release:0.2.0", result.Available );
    }

    [Theory]
    [InlineData( "https://updates.example.evil/releases" )]
    [InlineData( "http://updates.example/releases" )]
    [InlineData( "file:///tmp/release" )]
    [InlineData( "https://updates.example/releases?token=secret" )]
    public async Task UntrustedReleaseLinksFallBackToTheFeedOrigin( string page )
    {
        using var http = Client( "{\"version\":\"0.2.0\",\"notes_url\":\"" + page + "\"}" );
        var result = await Run( http );

        Assert.EndsWith( "Release notes: https://updates.example", result.Feedback.Format( UiText.English ), StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( "release:0.2.0" )]
    [InlineData( "release:0.2.0-rc.1" )]
    public void ReleaseNoticesSurviveRestartAndFailedAttempts( string identity )
    {
        var path = Path.Combine( _root, "update-check" );
        var now = DateTimeOffset.UtcNow;
        UpdateCheckRecord.Load( path ).Save( now, identity );
        UpdateCheckRecord.Load( path ).Save( now.AddHours( 1 ), null );
        var record = UpdateCheckRecord.Load( path );

        Assert.Equal( identity, record.Announced );
        Assert.False( record.Due( now.AddHours( 2 ), 24 ) );
    }

    [Fact]
    public void AlternatingSourceAndReleaseResultsDoNotRepeatEitherNotice( )
    {
        var path = Path.Combine( _root, "update-check" );
        var now = DateTimeOffset.UtcNow;
        UpdateCheckRecord.Load( path ).Save( now, "release:0.2.0" );
        UpdateCheckRecord.Load( path ).Save( now, "2222222222222222222222222222222222222222" );
        var record = UpdateCheckRecord.Load( path );

        Assert.True( record.WasAnnounced( "release:0.2.0" ) );
        Assert.True( record.WasAnnounced( "2222222222222222222222222222222222222222" ) );
        Assert.False( record.WasAnnounced( "release:0.3.0" ) );
        record.Save( now, "release:0.3.0" );
        var reloaded = UpdateCheckRecord.Load( path );

        Assert.True( reloaded.WasAnnounced( "release:0.3.0" ) );
        Assert.True( reloaded.WasAnnounced( "2222222222222222222222222222222222222222" ) );
    }

    [Theory]
    [InlineData( "{\"version\":\"0.2.0\"}", "release:0.2.0", false )]
    [InlineData( "{\"version\":\"0.1.0\"}", null, false )]
    [InlineData( "{\"version\":\"0.0.1\"}", null, false )]
    [InlineData( "{\"version\":\"0.2.0-rc.1\"}", null, false )]
    [InlineData( "{\"tag_name\":\"v0.2.0\",\"draft\":true}", null, false )]
    [InlineData( "broken", "2222222222222222222222222222222222222222", true )]
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    [Trait( "Category", "Linux" )]
    public async Task SourceInstallsUseGitOnlyWhenTheFeedFails( string json, string? available, bool gitCalled )
    {
        using var git = new StandInTool( "printf 'call' > \"$0.calls\"\nprintf '2222222222222222222222222222222222222222\\trefs/heads/main\\n'" );
        using var http = Client( json );
        var source = new UpdateCheck( git.Folder, "1111111111111111111111111111111111111111", git.Path );
        var result = await new ReleaseUpdateCheck( http, Build, new( ) { UpdateFeedUrl = FeedUrl }, source )
            .RunAsync( TestContext.Current.CancellationToken );

        Assert.False( result.Failed );
        Assert.Equal( available, result.Available );
        Assert.Equal( gitCalled, File.Exists( git.Path + ".calls" ) );
        Assert.Equal( gitCalled, result.Warning is not null );
    }

    public void Dispose( ) => Directory.Delete( _root, true );

    private static Task<UpdateResult> Run( HttpClient http, bool includePreReleases = false ) =>
        new ReleaseFeedClient( http ).RunAsync( FeedUrl, Build, includePreReleases, TestContext.Current.CancellationToken );

    private static HttpClient Client( string json ) => new( new Handler( ( _, _ ) => Task.FromResult( Response( json ) ) ) );

    private static HttpResponseMessage Response( string json ) =>
        new( HttpStatusCode.OK ) { Content = new StringContent( json, Encoding.UTF8, "application/json" ) };

    private sealed class Handler( Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send ) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync( HttpRequestMessage request, CancellationToken cancellationToken ) =>
            send( request, cancellationToken );
    }

    private sealed class CountingStream( byte[] bytes ) : MemoryStream( bytes )
    {
        internal int ReadBytes { get; private set; }

        public override async ValueTask<int> ReadAsync( Memory<byte> buffer, CancellationToken cancellationToken = default )
        {
            var count = await base
                .ReadAsync( buffer, cancellationToken )
                .ConfigureAwait( false );

            ReadBytes += count;

            return count;
        }
    }
}
