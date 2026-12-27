using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;

namespace Wayscriber.TestSupport;

internal sealed partial class FakeWaylandCompositor
{
    /// <summary>Answers every withheld feedback as presented or discarded, before the reply to the next roundtrip.</summary>
    public void ReleaseFeedback( bool presented ) => _posted.Enqueue( ( ) =>
    {
        foreach ( var feedback in _withheldFeedback )
        {
            AnswerFeedback( feedback, presented );
        }

        _withheldFeedback.Clear( );
    } );

    public static FakeGlobal[] OverlayGlobals( ) =>
    [
        new( 101, "wl_compositor", 4 ), new( 102, "wl_shm", 1 ), new( 103, "zwlr_layer_shell_v1", 4 ),
        new( 104, "wl_seat", 5 ),
    ];

    public void OutputScale( string name, int scale, bool commit ) => _posted.Enqueue( ( ) =>
    {
        var output = _outputs.Single( pair => pair.Value.Name == name ).Key;

        Send( output, 3, I32( scale ) );
        if ( commit )
        {
            Send( output, 2 );
        }
    } );

    /// <summary>The bound `wl_output` object of the output with this name.</summary>
    internal uint OutputObject( string name ) => _outputs.Single( pair => pair.Value.Name == name ).Key;

    public void RepeatInfo( int rate, int delay ) => Send( RequireKeyboard( ), 5, I32( rate ), I32( delay ) );

    public void PingXdg( ) => _posted.Enqueue( ( ) => Send( _objects.Single( pair => pair.Value == "xdg_wm_base" )
        .Key, 0, U32( 777 ) ) );

    public uint ConfigureLayer( uint width, uint height, string? outputName = null )
    {
        var surface = outputName is null ? RequireLayerSurfaceSurface( ) : RequireOverlaySurface( outputName );
        var serial = NextSerial( );
        Send( _layerSurfaces[surface], 0, U32( serial ), U32( width ), U32( height ) );

        return serial;
    }

    public void SeatCapabilities( uint capabilities ) => _posted.Enqueue( ( ) => Send( _seat, 0, U32( capabilities ) ) );

    public void Preedit( string? text, int begin, int end ) =>
        Send( RequireTextInput( ), 2, text is null ? U32( 0 ) : Str( text ), I32( begin ), I32( end ) );

    public void CommitText( string? text ) => Send( RequireTextInput( ), 3, text is null ? U32( 0 ) : Str( text ) );

    public void TextDone( uint serial ) => Send( RequireTextInput( ), 5, U32( serial ) );

    public void TextEnter( ) => TextEnter( RequireOverlaySurface( ) );

    public void TextEnter( uint surface ) => Send( RequireTextInput( ), 0, U32( surface ) );

    public void TextLeave( ) => TextLeave( RequireOverlaySurface( ) );

    public void TextLeave( uint surface ) => Send( RequireTextInput( ), 1, U32( surface ) );

    public void DeleteSurrounding( uint before, uint after ) => Send( RequireTextInput( ), 4, U32( before ), U32( after ) );

    private uint RequireTextInput( ) => _textInput != 0 ? _textInput : throw new InvalidOperationException( "The client has no text input." );

    public void AnnounceGlobal( FakeGlobal global ) => _posted.Enqueue( ( ) => SendGlobal( global ) );

    public void RemoveGlobal( uint name ) => Send( _registry, 1, U32( name ) );

    /// <summary>Gives the keyboard focus to the overlay surface: <c>wl_keyboard.enter</c> with no keys held.</summary>
    public void EnterKeyboard( string? outputName = null )
    {
        Send( RequireKeyboard( ), 1, U32( NextSerial( ) ), U32( RequireOverlaySurface( outputName ) ), U32( 0 ) );
        SendModifiers( 0 );
    }

    /// <summary>Takes the keyboard focus from the overlay surface: <c>wl_keyboard.leave</c>.</summary>
    public void LeaveKeyboard( string? outputName = null ) => Send( RequireKeyboard( ), 2, U32( NextSerial( ) ), U32( RequireOverlaySurface( outputName ) ) );

    /// <summary>Tells the overlay surface that it entered the bound output <paramref name = "name"/>: <c>wl_surface.enter</c>.</summary>
    public void EnterOutput( string name ) => Send( RequireOverlaySurface( ), 0, U32( _outputs.Single( pair => pair.Value.Name == name )
        .Key ) );

    /// <summary>Tells the overlay surface that it left the bound output <paramref name = "name"/>: <c>wl_surface.leave</c>.</summary>
    public void LeaveOutput( string name ) => Send( RequireOverlaySurface( ), 1, U32( _outputs.Single( pair => pair.Value.Name == name )
        .Key ) );

    /// <summary>Asks the xdg-shell overlay to close: <c>xdg_toplevel.close</c>.</summary>
    public void CloseToplevel( ) => Send( _xdgToplevels.Values.Single( ), 1 );

    /// <summary>Presses or releases the evdev key <paramref name = "key"/>: <c>wl_keyboard.key</c>.</summary>
    public void Key( uint key, bool pressed ) => Send( RequireKeyboard( ), 3, U32( NextSerial( ) ), U32( 0 ), U32( key ), U32( pressed ? 1u : 0u ) );

    /// <summary>Presses and releases <paramref name = "key"/> while <paramref name = "modifiers"/> are held, in order.</summary>
    public void Chord( uint key, params uint[] modifiers )
    {
        var depressed = 0u;
        foreach ( var modifier in modifiers )
        {
            Key( modifier, pressed: true );
            depressed |= ChordModifierMask( modifier );
            SendModifiers( depressed );
        }

        Key( key, pressed: true );
        Key( key, pressed: false );
        foreach ( var modifier in modifiers.Reverse( ) )
        {
            Key( modifier, pressed: false );
            depressed &= ~ChordModifierMask( modifier );
            SendModifiers( depressed );
        }
    }

    // The fixed pc+us keymap sent by DescriptorSender uses these XKB modifier indices. Wayland clients take their state from
    // wl_keyboard.modifiers, rather than deriving it from wl_keyboard.key presses and releases.
    private static uint ChordModifierMask( uint key )
    {
        switch ( key )
        {
            case 42 or 54:
                return 1u << 0; // Shift.
            case 29 or 97:
                return 1u << 2; // Control.
            case 56:
                return 1u << 3; // Mod1 (left Alt).
            case 125 or 126:
                return 1u << 6; // Mod4 (Super).
            default:
                throw new ArgumentOutOfRangeException( nameof( key ), key, "Not a supported chord modifier in the fixture's keymap." );
        }
    }

    private void SendModifiers( uint depressed ) => Send( RequireKeyboard( ), 4, U32( NextSerial( ) ), U32( depressed ), U32( 0 ), U32( 0 ), U32( 0 ) );

    /// <summary>Moves the pointer onto the layer surface at (<paramref name = "x"/>, <paramref name = "y"/>): <c>wl_pointer.enter</c>.</summary>
    public void EnterPointer( int x, int y, string? outputName = null )
    {
        Send( RequirePointer( ), 0, U32( NextSerial( ) ), U32( RequireOverlaySurface( outputName ) ), Fixed( x ), Fixed( y ) );
        Send( RequirePointer( ), 5 );
    }

    /// <summary>Moves the pointer within the layer surface to (<paramref name = "x"/>, <paramref name = "y"/>): <c>wl_pointer.motion</c>.</summary>
    public void MovePointer( int x, int y )
    {
        Send( RequirePointer( ), 2, U32( 0 ), Fixed( x ), Fixed( y ) );
        Send( RequirePointer( ), 5 );
    }

    /// <summary>Presses or releases the left button: <c>wl_pointer.button</c>.</summary>
    public void LeftButton( bool pressed ) => Button( 0x110, pressed );

    public void Button( uint button, bool pressed )
    {
        Send( RequirePointer( ), 3, U32( NextSerial( ) ), U32( 0 ), U32( button ), U32( pressed ? 1u : 0u ) );
        Send( RequirePointer( ), 5 );
    }

    public void Scroll( bool horizontal, int steps )
    {
        Send( RequirePointer( ), 8, U32( horizontal ? 1u : 0u ), U32( unchecked(( uint ) steps) ) );
        Send( RequirePointer( ), 5 );
    }

    /// <summary>Whether the client closed its connection within <paramref name="limit"/>.</summary>
    public bool WaitForHangUp( TimeSpan limit ) => _transport.WaitForHangUp( limit );

    public void Dispose( )
    {
        // Disposed last to first, so that the serving thread has ended when the descriptors close.
        using var memory = Memory;
        using var transport = _transport;

        transport.Socket.Dispose( );
        _client?.Dispose( );
    }

    private void Serve( )
    {
        try
        {
            using var client = _transport.Socket.Accept( );
            _client = client;
            var pending = new List<byte>( );
            var chunk = new byte[4096];
            while ( true )
            {
                var read = Memory.Receive( client, chunk );
                if ( read == 0 )
                {
                    _transport.SignalHangUp( );

                    return;
                }

                pending.AddRange( chunk.AsSpan( 0, read ) );
                while ( pending.Count >= 8 )
                {
                    var size = ( int ) (BinaryPrimitives.ReadUInt32LittleEndian( pending
                                            .GetRange( 4, 4 )
                                            .ToArray( ) ) >>
                                        16);

                    if ( pending.Count < size )
                    {
                        break;
                    }

                    var message = pending
                        .GetRange( 0, size )
                        .ToArray( );

                    pending.RemoveRange( 0, size );
                    Handle( message );
                }
            }
        }
        catch ( Exception error ) when ( error is SocketException or ObjectDisposedException )
        {
        }
        catch ( Exception error )
        {
            // Closing the socket ends the client's blocked roundtrip instead of hanging the test.
            Failure = error;
            _client?.Dispose( );
        }
    }

    private void Handle( byte[] message )
    {
        var sender = BinaryPrimitives.ReadUInt32LittleEndian( message );
        var opcode = BinaryPrimitives.ReadUInt32LittleEndian( message.AsSpan( 4 ) ) & 0xFFFF;
        var args = message.AsSpan( 8 );

        // Keys are "interface/opcode"; each case names the request.
        switch ( $"{_objects.GetValueOrDefault( sender )}/{opcode}" )
        {
            case "wl_display/0": // sync
                var callback = BinaryPrimitives.ReadUInt32LittleEndian( args );
                while ( _posted.TryDequeue( out var change ) )
                {
                    change( );
                }

                if ( Gestures.WheelReplay.TryHoldSync( callback ) )
                {
                    Record( $"wl_display.sync {callback}" );

                    break;
                }

                Send( callback, 0, U32( NextSerial( ) ) );
                Send( DisplayId, 1, U32( callback ) );

                break;
            case "wl_display/1": // get_registry
                _registry = BinaryPrimitives.ReadUInt32LittleEndian( args );
                _objects[_registry] = "wl_registry";
                foreach ( var global in _initial )
                {
                    SendGlobal( global );
                }

                break;
            case "wl_registry/0": // bind
                Bind( args );

                break;
            case "wp_presentation/0": // destroy
                break;
            case "wp_presentation/1": // feedback
                Record( "wp_presentation.feedback" );
                _surfaces[BinaryPrimitives.ReadUInt32LittleEndian( args )]
                    .Feedback.Add( Create( args[4..], "wp_presentation_feedback" ) );

                break;
            case "wl_output/0": // release
                Record( $"wl_output.release {_outputs[sender].Name}" );

                break;
            case "zxdg_output_manager_v1/0": // destroy
                Record( "zxdg_output_manager_v1.destroy" );

                break;
            case "zxdg_output_manager_v1/1": // get_xdg_output
                var xdgOutput = BinaryPrimitives.ReadUInt32LittleEndian( args );
                var output = BinaryPrimitives.ReadUInt32LittleEndian( args[4..] );
                _objects[xdgOutput] = "zxdg_output_v1";
                _xdgOutputs[xdgOutput] = output;
                Record( $"zxdg_output_manager_v1.get_xdg_output {_outputs[output].Name}" );
                FakeOutputMessages.SendXdg( this, xdgOutput, output, _outputs[output] );

                break;
            case "zxdg_output_v1/0": // destroy
                Record( $"zxdg_output_v1.destroy {_outputs[_xdgOutputs[sender]].Name}" );

                break;
            default:
                var request = $"{_objects.GetValueOrDefault( sender )}/{opcode}";
                if ( !Gestures.Handle( sender, request, args ) && !Gestures.WheelReplay.Handle( sender, request, args ) &&
                     !Cursor.Handle( sender, request, args ) && !Memory.Handle( sender, request, args ) &&
                     !HandleScalingRequest( sender, request, args ) && !HandleTabletRequest( sender, request, args ) &&
                     !HandleCaptureRequest( sender, request, args ) && !HandleExtendedRequest( sender, request, args ) )
                {
                    HandleSurfaceRequest( sender, request, args );
                }

                break;
        }
    }

    private bool RecordSurfaceState( string request, ReadOnlySpan<byte> args )
    {
        switch ( request )
        {
            case "wl_surface/9":
                Record( $"damage buffer {BinaryPrimitives.ReadInt32LittleEndian( args )},{BinaryPrimitives.ReadInt32LittleEndian( args[4..] )}," +
                        $"{BinaryPrimitives.ReadInt32LittleEndian( args[8..] )},{BinaryPrimitives.ReadInt32LittleEndian( args[12..] )}" );

                return true;
            case "wl_surface/8":
                Record( "buffer scale " + BinaryPrimitives.ReadInt32LittleEndian( args ) );

                return true;
            case "wl_surface/2":
                Record( $"damage {BinaryPrimitives.ReadInt32LittleEndian( args )},{BinaryPrimitives.ReadInt32LittleEndian( args[4..] )}," +
                        $"{BinaryPrimitives.ReadInt32LittleEndian( args[8..] )},{BinaryPrimitives.ReadInt32LittleEndian( args[12..] )}" );

                return true;
            case "wl_surface/4":
                Record( BinaryPrimitives.ReadUInt32LittleEndian( args ) == 0 ? "opaque null" : "opaque full" );

                return true;
            case "wl_surface/5":
                var inputRegion = BinaryPrimitives.ReadUInt32LittleEndian( args );
                var empty = _regions.IsEmpty( inputRegion );
                Record( inputRegion == 0 ? "input full" : empty ? "input empty" : "input populated" );

                return true;
            case "zwlr_layer_surface_v1/1":
                Record( "anchor " + BinaryPrimitives.ReadUInt32LittleEndian( args ) );

                return true;
            case "zwlr_layer_surface_v1/2":
                Record( "exclusive zone " + BinaryPrimitives.ReadInt32LittleEndian( args ) );

                return true;
            default:
                return false;
        }
    }
}
