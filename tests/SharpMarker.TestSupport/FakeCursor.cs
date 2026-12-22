using System.Buffers.Binary;

namespace SharpMarker.TestSupport;

/// <summary>
/// The pointer's image as the client sets it. The surface that carries it is recorded under names of its own, apart from the overlay's.
/// </summary>
internal sealed class FakeCursor( FakeWaylandCompositor server )
{
    private readonly Dictionary<uint, (int Width, int Height)> _buffers = [];

    private uint _surface;

    internal bool Handle( uint sender, string request, ReadOnlySpan<byte> args )
    {
        switch ( request )
        {
            case "wl_pointer/0": // set_cursor
                SetCursor( args );

                return true;
            case "wl_shm_pool/0": // create_buffer
                _buffers[BinaryPrimitives.ReadUInt32LittleEndian( args )] = (BinaryPrimitives.ReadInt32LittleEndian( args[8..] ),
                    BinaryPrimitives.ReadInt32LittleEndian( args[12..] ));

                return false;
            default:
                return sender == _surface && HandleImage( request, args );
        }
    }

    private void SetCursor( ReadOnlySpan<byte> args )
    {
        var surface = BinaryPrimitives.ReadUInt32LittleEndian( args[4..] );
        if ( surface == 0 )
        {
            server.Record( "wl_pointer.set_cursor null" );

            return;
        }

        _surface = surface;
        server.Record( "wl_pointer.set_cursor surface" );
        server.Record( $"cursor hotspot {BinaryPrimitives.ReadInt32LittleEndian( args[8..] )},{BinaryPrimitives.ReadInt32LittleEndian( args[12..] )}" );
    }

    private bool HandleImage( string request, ReadOnlySpan<byte> args )
    {
        switch ( request )
        {
            case "wl_surface/0": // destroy; another surface may take the id
                _surface = 0;

                return false;
            case "wl_surface/1": // attach
                var (width, height) = _buffers[BinaryPrimitives.ReadUInt32LittleEndian( args )];
                server.Record( $"cursor buffer {width}x{height}" );

                return true;
            case "wl_surface/2": // damage
                return true;
            case "wl_surface/6": // commit
                server.Record( "cursor commit" );

                return true;
            case "wl_surface/8": // set_buffer_scale
                server.Record( "cursor scale " + BinaryPrimitives.ReadInt32LittleEndian( args ) );

                return true;
            default:
                return false;
        }
    }
}
