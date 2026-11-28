using SharpMarker.Services.Updates;

namespace SharpMarker.Services.Tests;

[CollectionDefinition( "Update environment", DisableParallelization = true )]
public sealed class UpdateEnvironmentCollection;

[Collection( "Update environment" )]
public sealed class UpdateEnvironmentTests
{
    [Fact]
    public async Task TheEnvironmentSwitchDisablesEvenExplicitChecksWithoutHttpOrGit( )
    {
        var previous = Environment.GetEnvironmentVariable( "WAYSCRIBER_DISABLE_UPDATE_CHECK" );
        try
        {
            Environment.SetEnvironmentVariable( "WAYSCRIBER_DISABLE_UPDATE_CHECK", "1" );
            using var http = new HttpClient( new ForbiddenHttp( ) );
            var source = new UpdateCheck( "/unused", "1111111111111111111111111111111111111111", "/forbidden" );
            var result = await new ReleaseUpdateCheck( http, "0.1.0", new( ) { UpdateCheck = true }, source )
                .RunAsync( TestContext.Current.CancellationToken );

            Assert.True( ReleaseUpdateCheck.IsDisabled );
            Assert.Null( result.Available );
            Assert.False( result.Failed );
        }
        finally
        {
            Environment.SetEnvironmentVariable( "WAYSCRIBER_DISABLE_UPDATE_CHECK", previous );
        }
    }

    private sealed class ForbiddenHttp : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync( HttpRequestMessage request, CancellationToken cancellationToken ) =>
            throw new InvalidOperationException( "The disabled check must not send HTTP" );
    }
}
