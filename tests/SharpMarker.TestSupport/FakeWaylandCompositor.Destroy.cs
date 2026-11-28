using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;

namespace SharpMarker.TestSupport;

internal sealed partial class FakeWaylandCompositor
{
    /// <summary>Forgets a destroyed object and lets the client reuse its id: <c>wl_display.delete_id</c>.</summary>
    internal void Destroy( uint id )
    {
        FakeObjectLifetime.Forget( _objects, _roleOutputs, id, Record );
        Send( DisplayId, 1, U32( id ) );
    }

    internal uint RequirePointer( ) => _pointer != 0 ? _pointer : throw new InvalidOperationException( "The client has no pointer." );

    internal uint RequireTouch( ) => _touch != 0 ? _touch : throw new InvalidOperationException( "The client has no touch device." );

    private uint RequireKeyboard( ) => _keyboard != 0 ? _keyboard : throw new InvalidOperationException( "The client has no keyboard." );

    private uint RequireLayerSurfaceSurface( ) =>
        _layerSurface != 0 ? _layerSurface : throw new InvalidOperationException( "The client has no layer surface." );

    /// <summary>The surface that holds the overlay's shell role: its layer surface, otherwise its xdg-shell surface.</summary>
    internal uint RequireOverlaySurface( string? outputName = null ) =>
        FakeSurfaceTargets.ForOverlay( _roleOutputs, outputName, _layerSurface, _xdgRoleSurface );

    private void Bind( ReadOnlySpan<byte> args )
    {
        var name = BinaryPrimitives.ReadUInt32LittleEndian( args );
        var length = ( int ) BinaryPrimitives.ReadUInt32LittleEndian( args[4..] );
        var @interface = Encoding.UTF8.GetString( args.Slice( 8, length - 1 ) );
        var rest = args[(8 + ((length + 3) & ~3))..];
        var version = BinaryPrimitives.ReadUInt32LittleEndian( rest );
        var id = BinaryPrimitives.ReadUInt32LittleEndian( rest[4..] );
        _objects[id] = @interface;
        if ( _globals[name].Output is not { } output )
        {
            Record( $"bind {@interface} v{version}" );
            if ( @interface == "zwlr_screencopy_manager_v1" )
            {
                _screencopyVersion = version;
            }

            if ( @interface == "wl_seat" )
            {
                _seat = id;
                Send( id, 0, U32( PointerAndKeyboard ) );
            }

            return;
        }

        _outputs[id] = output with { BoundVersion = version };
        Record( $"bind {@interface} v{version} {output.Name}" );
        Send( id, 0, I32( output.X ), I32( output.Y ), I32( 600 ), I32( 340 ),
            I32( 0 ), Str( output.Make ), Str( output.Model ), I32( 0 ) );

        Send( id, 1, U32( 3 ), I32( output.ModeWidth ), I32( output.ModeHeight ), I32( 60000 ) );
        FakeOutputMessages.SendDetails( this, id, output, version );
    }

    internal void SendGlobal( FakeGlobal global )
    {
        _globals[global.Name] = global;
        Send( _registry, 0, U32( global.Name ), Str( global.Interface ), U32( global.Version ) );
    }

    internal void Record( string request )
    {
        lock ( _requests )
        {
            _requests.Add( request );
            _requestTimes.Add( System.Diagnostics.Stopwatch.GetTimestamp( ) );
        }
    }

    /// <summary>Sends one event; the lock keeps events sent by a test from interleaving with the server's replies.</summary>
    internal void Send( uint sender, ushort opcode, params byte[][] args )
    {
        var body = args
            .SelectMany( arg => arg )
            .ToArray( );

        var message = new byte[8 + body.Length];
        BinaryPrimitives.WriteUInt32LittleEndian( message, sender );
        BinaryPrimitives.WriteUInt32LittleEndian( message.AsSpan( 4 ), (( uint ) message.Length << 16) | opcode );
        body.CopyTo( message, 8 );
        lock ( _sendLock )
        {
            var client = _client ?? throw new InvalidOperationException( "No client is connected." );
            try
            {
                var sent = 0;
                while ( sent < message.Length )
                {
                    sent += client.Send( message.AsSpan( sent ) );
                }
            }
            catch ( SocketException error ) when ( error.SocketErrorCode is SocketError.Shutdown
                                                      or SocketError.ConnectionReset
                                                      or SocketError.ConnectionAborted
                                                      or SocketError.NotConnected )
            {
                // A departing client may still have queued unmap requests. Keep reading them when it no longer accepts events.
            }
        }
    }

    /// <summary>A 24.8 fixed-point number.</summary>
    internal static byte[] Fixed( int value ) => I32( value * 256 );

    internal static byte[] U32( uint value )
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian( bytes, value );

        return bytes;
    }

    internal static byte[] I32( int value ) => U32( unchecked(( uint ) value) );

    internal uint NextSerial( ) => Interlocked.Increment( ref _serial );

    /// <summary>A length that counts the terminating NUL, the bytes and the NUL, padded to 32 bits.</summary>
    internal static byte[] Str( string value )
    {
        var text = Encoding.UTF8.GetBytes( value );
        var bytes = new byte[4 + ((text.Length + 1 + 3) & ~3)];
        BinaryPrimitives.WriteUInt32LittleEndian( bytes, ( uint ) text.Length + 1 );
        text.CopyTo( bytes, 4 );

        return bytes;
    }
}

/// <summary>Retires a wire identity and any overlay target metadata before its id can be reused.</summary>
internal static class FakeObjectLifetime
{
    internal static void Forget( Dictionary<uint, string> objects, Dictionary<uint, FakeOutput> surfaces, uint id, Action<string> record )
    {
        if ( surfaces.Remove( id, out var output ) )
        {
            record( "surface destroyed " + output.Name );
        }

        objects.Remove( id );
    }
}
