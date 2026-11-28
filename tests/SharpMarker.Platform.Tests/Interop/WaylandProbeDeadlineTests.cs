using System.Net.Sockets;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class WaylandProbeDeadlineTests
{
    [Theory( Timeout = 10_000 )]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AStalledRegistryReadClosesItsConnectionOnDeadlineOrCancellation( bool cancel )
    {
        var testStop = TestContext.Current.CancellationToken;
        var directory = Directory.CreateTempSubdirectory( "sm-stalled-wayland-" );
        try
        {
            using var inheritedSocket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
            using var server = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
            var path = Path.Combine( directory.FullName, "wayland" );
            server.Bind( new UnixDomainSocketEndPoint( path ) );
            server.Listen( 1 );

            using var stop = new CancellationTokenSource( );
            var budget = cancel ? TimeSpan.FromSeconds( 5 ) : TimeSpan.FromMilliseconds( 100 );
            var reading = Task.Run( ( ) => WaylandGlobals.Read( path, budget, stop.Token ), testStop );
            using var peer = await server.AcceptAsync( testStop ).AsTask( ).WaitAsync( TimeSpan.FromSeconds( 2 ), testStop );
            try
            {
                if ( cancel )
                {
                    stop.Cancel( );
                    await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => reading.WaitAsync( TimeSpan.FromSeconds( 2 ), testStop ) );
                }
                else
                {
                    var snapshot = await reading.WaitAsync( TimeSpan.FromSeconds( 2 ), testStop );
                    Assert.False( snapshot.Connected );
                    Assert.NotEmpty( snapshot.Error! );
                    Assert.Empty( snapshot.Globals );
                }

                // Consume any queued requests: EOF proves the native display socket was closed before the probe returned.
                using var deadline = new CancellationTokenSource( TimeSpan.FromSeconds( 2 ) );
                var bytes = new byte[4096];
                while ( await peer.ReceiveAsync( bytes, SocketFlags.None, deadline.Token ) != 0 )
                {
                }
            }
            finally
            {
                // Also unblock the original implementation when the regression fails, leaving no stuck test worker behind.
                peer.Dispose( );
                try
                {
                    await reading.WaitAsync( TimeSpan.FromSeconds( 2 ), testStop );
                }
                catch ( OperationCanceledException )
                {
                }
            }
        }
        finally
        {
            directory.Delete( true );
        }
    }
}
