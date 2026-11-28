using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;
using SharpMarker.Services;

namespace SharpMarker.Services.Tests;

public sealed partial class ControlFrameTests
{
    [Theory]
    [InlineData( "toggle_help" )]
    [InlineData( "capture_region" )]
    public void ACommandRoundTripPostsTheNameAndAcknowledgesOnce( string name )
    {
        using var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        var requests = new ConcurrentQueue<ControlRequest>( );
        holder!.RegisterRequests( requests.Enqueue );

        Assert.True( DaemonInstance.RequestControl( _root.FullName, DaemonControl.ExecuteCommand, commandName: name ) );

        Assert.Equal( new ControlRequest( DaemonControl.ExecuteCommand, 0, name ), Assert.Single( requests ) );
    }

    [Fact]
    public void TheCommandByteAndLengthDoNotPostUntilTheWholeNameArrives( )
    {
        using var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        var requests = new ConcurrentQueue<ControlRequest>( );
        holder!.RegisterRequests( requests.Enqueue );
        using var client = Connect( );
        var frame = Frame( "toggle_help" );
        Assert.Equal( 2, client.Send( frame.AsSpan( 0, 2 ) ) );
        Thread.Sleep( 50 );
        Assert.Empty( requests );
        Assert.Equal( 3, client.Send( frame.AsSpan( 2, 3 ) ) );
        Thread.Sleep( 50 );
        Assert.Empty( requests );
        client.Send( frame.AsSpan( 5 ) );

        var reply = new byte[1];
        Assert.Equal( 1, client.Receive( reply ) );
        Assert.Equal( ( byte ) 'C', reply[0] );
        Assert.Equal( "toggle_help", Assert.Single( requests ).CommandName );
    }

    [Theory]
    [InlineData( new byte[] { ( byte ) 'C' } )]
    [InlineData( new byte[] { ( byte ) 'C', 0 } )]
    [InlineData( new byte[] { ( byte ) 'C', 65 } )]
    [InlineData( new byte[] { ( byte ) 'C', 11, ( byte ) 't' } )]
    [InlineData( new byte[] { ( byte ) 'C', 2, 0xc0, 0xaf } )]
    public void InvalidOrIncompleteCommandFramesPostNothingAndLeaveTheListenerWorking( byte[] frame )
    {
        using var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        var requests = new ConcurrentQueue<ControlRequest>( );
        holder!.RegisterRequests( requests.Enqueue );
        using ( var client = Connect( ) )
        {
            client.Send( frame );
            client.Shutdown( SocketShutdown.Send );
            Assert.Equal( 0, client.Receive( new byte[1] ) );
        }

        Assert.Empty( requests );
        Assert.True( DaemonInstance.RequestShow( _root.FullName ) );
        Assert.Equal( DaemonControl.Show, Assert.Single( requests ).Control );
    }

    [Theory]
    [InlineData( "not_a_command" )]
    [InlineData( "set_drawing_color" )]
    [InlineData( "capture_full" )]
    [InlineData( "toggle_help\0" )]
    [InlineData( "set_selection_stroke_color" )]
    [InlineData( "set_selection_thickness" )]
    [InlineData( "set_selection_fill" )]
    [InlineData( "set_selection_background" )]
    [InlineData( "set_selection_opacity" )]
    [InlineData( "set_selection_font_size" )]
    [InlineData( "set_selection_callout_radius" )]
    [InlineData( "set_selection_arrow_head_length" )]
    [InlineData( "set_selection_arrow_head_angle" )]
    [InlineData( "set_selection_text" )]
    public void TheDaemonRefusesUnknownInternalAndUnresolvedNamesAndTheClientReportsFailure( string name )
    {
        using var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        var requests = new ConcurrentQueue<ControlRequest>( );
        holder!.RegisterRequests( requests.Enqueue );

        var error = Assert.Throws<InvalidOperationException>( ( ) =>
            DaemonInstance.RequestControl( _root.FullName, DaemonControl.ExecuteCommand, commandName: name ) );

        Assert.Contains( "did not accept command '" + name + "'", error.Message );
        Assert.Empty( requests );
    }

    [Theory]
    [InlineData( "toggle_help" )]
    [InlineData( "unknown_command" )]
    public void AnActiveHolderRefusesEveryCompleteCommandWithItsActiveReply( string name )
    {
        using var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: false );
        using var client = Connect( );
        client.Send( Frame( name ) );
        var reply = new byte[1];
        Assert.Equal( 1, client.Receive( reply ) );
        Assert.Equal( ( byte ) 'A', reply[0] );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AnOlderOrUnresponsiveDaemonFailsWithinTheClientBudgetWithoutResending( bool silent )
    {
        using var holder = DaemonInstance.Acquire( _root.FullName );
        using var listener = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        listener.Bind( new UnixDomainSocketEndPoint( Path.Combine( _root.FullName, "activation.sock" ) ) );
        listener.Listen( 2 );
        var request = Task.Run( ( ) => Assert.Throws<InvalidOperationException>( ( ) =>
            DaemonInstance.RequestControl( _root.FullName, DaemonControl.ExecuteCommand, commandName: "toggle_help" ) ) );

        using var peer = await listener.AcceptAsync( TestContext.Current.CancellationToken );
        var buffer = new byte[64];
        Assert.True( peer.Receive( buffer ) > 0 );
        if ( !silent )
        {
            peer.Shutdown( SocketShutdown.Both );
        }

        var error = await request.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        if ( silent )
        {
            Assert.Contains( "did not answer in time", error.Message );
            Assert.DoesNotContain( "Restart", error.Message );
        }
        else
        {
            Assert.Contains( "Restart the daemon after an update", error.Message );
        }

        Assert.False( listener.Poll( 0, SelectMode.SelectRead ), "A written command must not be resent" );
    }

    private static byte[] Frame( string name ) => [( byte ) 'C', ( byte ) Encoding.UTF8.GetByteCount( name ), .. Encoding.UTF8.GetBytes( name )];
}
