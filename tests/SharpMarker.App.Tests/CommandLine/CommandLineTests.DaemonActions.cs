using System.Collections.Concurrent;
using System.Net.Sockets;
using SharpMarker.Services;

namespace SharpMarker.App.Tests;

public sealed partial class CommandLineTests
{
    [Fact]
    public async Task CommandListingIsSortedLabelledAndNeedsNoProfileOrDaemon( )
    {
        var result = await Run( "--list-commands" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Empty( result.Error );
        var lines = result.Output.Split( '\n', StringSplitOptions.RemoveEmptyEntries );
        Assert.Equal( lines.Order( StringComparer.Ordinal ), lines );
        Assert.Contains( "toggle_help\tHelp", lines );
        Assert.Contains( "capture_full\tScreenshot: full screen (Wayscriber name)", lines );
        Assert.DoesNotContain( lines, line => line.StartsWith( "set_drawing_color\t", StringComparison.Ordinal ) );
        Assert.DoesNotContain( lines, line => line.StartsWith( "set_selection_", StringComparison.Ordinal ) );
        Assert.False( Directory.Exists( _paths.StateDirectory ) );
    }

    [Theory]
    [InlineData( "--daemon-action", "toggle_help" )]
    [InlineData( "--daemon-action=toggle_help" )]
    [InlineData( "--daemon-action", "capture_full" )]
    [InlineData( "--daemon-action", "capture_region" )]
    public async Task CommandAliasesReachTheFramedRequestHandler( params string[] arguments )
    {
        using var holder = DaemonInstance.TryAcquire( _paths.StateDirectory, daemon: true );
        var requests = new ConcurrentQueue<RemoteCommandRequest>( );
        RegisterRemoteRequests( holder!, requests );

        var result = await Run( arguments );

        Assert.Equal( 0, result.ExitCode );
        Assert.Empty( result.Error );
        var name = arguments.Last( );
        var expected = name switch
        {
            "capture_full" => "capture_full_screen",
            "capture_region" => "capture_region",
            _ => "toggle_help"
        };

        Assert.Equal( expected, DaemonCommands.Resolve( Assert.Single( requests ).Command! )!.CommandName );
    }

    [Theory]
    [InlineData( "--daemon-action" )]
    [InlineData( "--daemon-action=" )]
    [InlineData( "--daemon-action", "toggle_help", "--toggle" )]
    [InlineData( "--stop", "--daemon-action=toggle_help" )]
    [InlineData( "--daemon-action=toggle_help", "--active" )]
    [InlineData( "--list-commands", "--toggle" )]
    public async Task InvalidCommandActionsFailBeforeContactingTheHolder( params string[] arguments )
    {
        using var holder = DaemonInstance.TryAcquire( _paths.StateDirectory, daemon: true );
        var requests = new ConcurrentQueue<RemoteCommandRequest>( );
        RegisterRemoteRequests( holder!, requests );

        var result = await Run( arguments );

        Assert.Equal( 2, result.ExitCode );
        Assert.NotEmpty( result.Error );
        Assert.Empty( requests );
    }

    private static void RegisterRemoteRequests( DaemonInstance holder, ConcurrentQueue<RemoteCommandRequest> requests ) =>
        holder.RegisterDispatch( static ( _, _ ) => Task.FromResult( true ), TimeProvider.System, remote: ( request, _ ) =>
        {
            requests.Enqueue( request );

            return Task.FromResult( new RemoteCommandReply( RemoteReplyCode.Done ) );
        } );

    [Theory]
    [InlineData( false, "wayscriber --install-service." )]
    [InlineData( true, "Close the active overlay to release this profile." )]
    public async Task DaemonRequestsExplainAMissingDaemonOrAnActiveHolder( bool active, string next )
    {
        using var holder = active ? DaemonInstance.TryAcquire( _paths.StateDirectory, daemon: false ) : null;

        var result = await Run( active ? "--toggle" : "--daemon-action=toggle_help" );

        Assert.Equal( active ? 1 : 3, result.ExitCode );
        Assert.EndsWith( next, result.Error.Trim( ), StringComparison.Ordinal );
    }

    [Theory( Timeout = 10_000 )]
    [InlineData( 'X', "en", "instance is closing", "Wait for it to exit before trying again." )]
    [InlineData( 'X', "zh-CN", "正在退出", "请等待实例退出后重试。" )]
    public async Task RefusedDaemonRequestsGiveAdviceForTheReply( char reply, string language, string reason, string next )
    {
        using var holder = DaemonInstance.Acquire( _paths.StateDirectory );
        using var listener = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        listener.Bind( new UnixDomainSocketEndPoint( Path.Combine( _paths.StateDirectory, "activation.sock" ) ) );
        listener.Listen( 1 );
        var running = Run( "--toggle", $"--language={language}" );
        using var peer = await listener.AcceptAsync( TestContext.Current.CancellationToken );
        Assert.True( await peer.ReceiveAsync( new byte[64], SocketFlags.None, TestContext.Current.CancellationToken ) > 0 );
        await peer.SendAsync( new byte[] { ( byte ) reply }, SocketFlags.None, TestContext.Current.CancellationToken );

        var result = await running;

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( reason, result.Error, StringComparison.Ordinal );
        Assert.EndsWith( next, result.Error.Trim( ), StringComparison.Ordinal );
    }
}
