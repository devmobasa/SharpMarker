using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

public sealed class ScriptedProtocolTests
{
    [Fact]
    public void ShutdownRequestsAreStillRecordedWhenTheClientStopsReceivingReplies( )
    {
        using var compositor = new FakeWaylandCompositor( new FakeGlobal( 101, "wl_compositor", 4 ) );
        using var client = new WireClient( compositor.SocketPath );
        client.Registry( 2 );
        client.Bind( 101, "wl_compositor", 4, 3 );
        client.Send( 3, 0, WireClient.U32( 5 ) );
        client.Sync( );
        client.StopReceiving( );

        // One batch makes the failed reply precede the queued unmap, as a client's disconnect can during shutdown.
        client.SendBatch( (1, 0, [WireClient.U32( 2000 )]), (5, 1, [WireClient.U32( 0 ), WireClient.U32( 0 ), WireClient.U32( 0 )]), (5, 6, []) );

        Assert.True( SpinWait.SpinUntil( ( ) => compositor.Requests.Contains( "wl_surface.attach null" ), TimeSpan.FromSeconds( 2 ) ),
            string.Join( "\n", compositor.Requests ) );

        Assert.Null( compositor.Failure );
    }

    [Fact]
    public void XdgToplevelIsConfiguredOnTheInitialBufferlessCommit( )
    {
        using var compositor = new FakeWaylandCompositor( new FakeGlobal( 101, "wl_compositor", 4 ), new FakeGlobal( 105, "xdg_wm_base", 1 ) );
        using var client = new WireClient( compositor.SocketPath );
        client.Registry( 2 );
        client.Bind( 101, "wl_compositor", 4, 3 );
        client.Bind( 105, "xdg_wm_base", 1, 4 );
        client.Send( 3, 0, WireClient.U32( 5 ) ); // create_surface
        client.Send( 4, 2, WireClient.U32( 6 ), WireClient.U32( 5 ) ); // get_xdg_surface
        client.Send( 6, 1, WireClient.U32( 7 ) ); // get_toplevel
        client.Send( 5, 6 ); // commit
        var configure = client.Receive( );
        Assert.Equal( 7u, configure.Id );
        Assert.Equal( 0, configure.Opcode );
        Assert.Equal( 1920u, BinaryPrimitives.ReadUInt32LittleEndian( configure.Body ) );
        Assert.Equal( 1080u, BinaryPrimitives.ReadUInt32LittleEndian( configure.Body.AsSpan( 4 ) ) );
        var serial = client.Receive( );
        Assert.Equal( 6u, serial.Id );
        Assert.Equal( 0, serial.Opcode );
        client.Send( 6, 4, serial.Body );
        client.Sync( );
        Assert.Contains( "xdg_surface.ack_configure", compositor.Requests );
        Assert.Null( compositor.Failure );
    }

    [Fact]
    public void CursorShapeRecordsThePointerSerialAndChosenShape( )
    {
        using var compositor = new FakeWaylandCompositor( new FakeGlobal( 104, "wl_seat", 5 ), new FakeGlobal( 105, "wp_cursor_shape_manager_v1", 1 ) );
        using var client = new WireClient( compositor.SocketPath );
        client.Registry( 2 );
        client.Bind( 104, "wl_seat", 5, 3 );
        Assert.Equal( 3u, client.Receive( )
            .Id );

        client.Bind( 105, "wp_cursor_shape_manager_v1", 1, 4 );
        client.Send( 3, 0, WireClient.U32( 5 ) );
        client.Send( 4, 1, WireClient.U32( 6 ), WireClient.U32( 5 ) );
        client.Send( 6, 1, WireClient.U32( 42 ), WireClient.U32( 2 ) );
        client.Sync( );
        Assert.Contains( "wp_cursor_shape_device_v1.set_shape serial=42 shape=2", compositor.Requests );
        Assert.Null( compositor.Failure );
    }

    [Fact]
    public void TextInputScriptsPreeditCommitAndDoneWithUtf8Text( )
    {
        using var compositor = new FakeWaylandCompositor( new FakeGlobal( 104, "wl_seat", 5 ), new FakeGlobal( 105, "zwp_text_input_manager_v3", 1 ) );
        using var client = new WireClient( compositor.SocketPath );
        client.Registry( 2 );
        client.Bind( 104, "wl_seat", 5, 3 );
        client.Receive( );
        client.Bind( 105, "zwp_text_input_manager_v3", 1, 4 );
        client.Send( 4, 1, WireClient.U32( 5 ), WireClient.U32( 3 ) );
        client.Send( 5, 1 );
        client.Send( 5, 7 );
        client.Sync( );
        compositor.Preedit( "é🙂", 0, 2 );
        compositor.CommitText( "你好" );
        compositor.TextDone( 1 );
        var preedit = client.Receive( );
        Assert.Equal( 2, preedit.Opcode );
        Assert.Equal( "é🙂", WireClient.ReadString( preedit.Body ) );
        var commit = client.Receive( );
        Assert.Equal( 3, commit.Opcode );
        Assert.Equal( "你好", WireClient.ReadString( commit.Body ) );
        var done = client.Receive( );
        Assert.Equal( 5, done.Opcode );
        Assert.Equal( 1u, BinaryPrimitives.ReadUInt32LittleEndian( done.Body ) );
        Assert.Contains( "zwp_text_input_v3.enable", compositor.Requests );
        Assert.Contains( "zwp_text_input_v3.commit", compositor.Requests );
        Assert.Null( compositor.Failure );
    }

    // Independent wire client: expected messages do not come from the generated binding implementation.
    private sealed class WireClient : IDisposable
    {
        private readonly Socket _socket = new( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );

        private readonly NetworkStream _stream;

        private uint _callback = 1000;

        public WireClient( string path )
        {
            _socket.ReceiveTimeout = 3000;
            _socket.Connect( new UnixDomainSocketEndPoint( path ) );
            _stream = new NetworkStream( _socket );
            _stream.ReadTimeout = 3000;
        }

        public void Registry( uint id )
        {
            Send( 1, 1, U32( id ) );
            Sync( );
        }

        public void Bind( uint name, string protocol, uint version, uint id ) => Send( 2, 0, U32( name ), Str( protocol ), U32( version ), U32( id ) );

        public void StopReceiving( ) => _socket.Shutdown( SocketShutdown.Receive );

        public void Send( uint id, ushort opcode, params byte[][] args ) => SendBatch( (id, opcode, args) );

        public void SendBatch( params (uint Id, ushort Opcode, byte[][] Args)[] requests )
        {
            var messages = requests
                .SelectMany( request =>
                {
                    var body = request
                        .Args.SelectMany( value => value )
                        .ToArray( );

                    return U32( request.Id )
                        .Concat( U32( (( uint ) (body.Length + 8) << 16) | request.Opcode ) )
                        .Concat( body );
                } )
                .ToArray( );

            _stream.Write( messages );
        }

        public (uint Id, ushort Opcode, byte[] Body) Receive( )
        {
            var header = new byte[8];
            _stream.ReadExactly( header );
            var size = BinaryPrimitives.ReadUInt32LittleEndian( header.AsSpan( 4 ) );
            var body = new byte[(size >> 16) - 8];
            _stream.ReadExactly( body );

            return (BinaryPrimitives.ReadUInt32LittleEndian( header ), ( ushort ) size, body);
        }

        public void Sync( )
        {
            var callback = ++_callback;
            Send( 1, 0, U32( callback ) );
            while ( Receive( )
                        .Id !=
                    callback )
            {
            }

            var deleted = Receive( );
            Assert.Equal( 1u, deleted.Id );
        }

        public static byte[] U32( uint value )
        {
            var bytes = new byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian( bytes, value );

            return bytes;
        }

        private static byte[] Str( string text )
        {
            var data = Encoding.UTF8.GetBytes( text + '\0' );

            return [.. U32( ( uint ) data.Length ), .. data, .. new byte[(4 - data.Length % 4) % 4]];
        }

        public static string ReadString( byte[] bytes ) => Encoding.UTF8.GetString( bytes.AsSpan( 4,
            ( int ) BinaryPrimitives.ReadUInt32LittleEndian( bytes ) - 1 ) );

        public void Dispose( )
        {
            _stream.Dispose( );
            _socket.Dispose( );
        }
    }
}
