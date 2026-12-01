using SharpMarker.Config;
using SharpMarker.Services.Images;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
[Trait( "Category", "WindowsKnownFailure" )]
public sealed class ConfiguratorDiscoveryPipeTests
{
    [Fact( Timeout = 15_000 )]
    public async Task DiscoveryContinuesAfterReadyAndClosingSettingsStopsItsLiveFeed( )
    {
        // The child reads a startup payload, then reports Ready, then asks for another payload. Receiving that later request must work.
        using var tool = new StandInTool( "read startup\nprintf '%s\\n' \"$startup\" > \"$0.startup\"\n" +
            "printf '{\"event\":\"ready\"}\\n'\nsleep .1\nprintf '{\"version\":1,\"monitors\":{\"includeNew\":true}}\\n'\n" +
            "read refresh\nprintf '%s\\n' \"$refresh\" > \"$0.refresh\"\nexit 0\n" );
        var asked = new TaskCompletionSource<MonitorDiscoveryRequest>( TaskCreationOptions.RunContinuationsAsynchronously );
        var ended = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        void Receive( string line )
        {
            if ( MonitorDiscoveryProtocol.ReadRequest( line ) is { } request )
            {
                asked.TrySetResult( request );
            }
        }

        async Task Feed( Stream stream, CancellationToken stop )
        {
            try
            {
                using var writer = new StreamWriter( stream, leaveOpen: true ) { AutoFlush = true };
                await writer.WriteLineAsync( MonitorDiscoveryProtocol.Write( new MonitorDiscovery( 1, true, [] ) ) );
                var request = await asked.Task.WaitAsync( stop );
                Assert.True( request.Monitors.IncludeNew );
                await writer.WriteLineAsync( MonitorDiscoveryProtocol.Write( new MonitorDiscovery( 1, false, [] ) ) );
                await Task.Delay( Timeout.Infinite, stop );
            }
            finally
            {
                ended.TrySetResult( );
            }
        }

        var runner = new ConfiguratorRunner( feed: Feed, receivedLine: Receive );
        var result = await runner.RunAsync( new( tool.Path, [] ), TestContext.Current.CancellationToken );

        Assert.Null( result.Failure );
        Assert.True( ended.Task.IsCompleted );
        Assert.True( MonitorDiscoveryProtocol.Read( File.ReadAllText( tool.Path + ".startup" ) )!.Available );
        Assert.False( MonitorDiscoveryProtocol.Read( File.ReadAllText( tool.Path + ".refresh" ) )!.Available );
    }
}
