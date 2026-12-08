using System.Net.Sockets;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Services;

namespace SharpMarker.App.Tests;

public sealed partial class ProfileShutdownTests
{
    private static readonly TimeSpan SilentPeerReplyBudget = TimeSpan.FromMilliseconds( 250 );

    private static readonly TimeSpan SilentPeerTestTimeout = TimeSpan.FromSeconds( 5 );

    [Fact]
    public async Task StopReportsLocalizedShutdownUnconfirmedWhenConnectedPeerNeverReplies( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-silent-peer-" );
        try
        {
            var paths = AppPaths.ForProfile( root.FullName );
            using var holder = DaemonInstance.Acquire( paths.StateDirectory );
            using var listener = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
            listener.Bind( new UnixDomainSocketEndPoint( Path.Combine( paths.StateDirectory, ActivationSocket ) ) );
            listener.Listen( 1 );

            var options = LaunchOptions.Parse( ["--stop", "--language", UiLanguageNames.SimplifiedChinese] );
            using var errors = new StringWriter( );
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            timeout.CancelAfter( SilentPeerTestTimeout );

            var sent = Task.Run( ( ) => ActiveApplication.Run( options, paths, stopReplyBudget: SilentPeerReplyBudget, errors: errors ), timeout.Token );
            using var peer = await listener.AcceptAsync( timeout.Token );
            using var stream = new NetworkStream( peer );
            var exitCode = await sent.WaitAsync( timeout.Token );

            using var request = new MemoryStream( );
            await stream.CopyToAsync( request, timeout.Token );

            Assert.Equal( ( byte ) 'Q', Assert.Single( request.ToArray( ) ) );
            Assert.False( listener.Poll( TimeSpan.Zero, SelectMode.SelectRead ) );
            Assert.Equal( 1, exitCode );
            Assert.Contains( "无法确认 Wayscriber 是否已关闭。", errors.ToString( ) );
            Assert.Contains( "wayscriber --doctor", errors.ToString( ) );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
