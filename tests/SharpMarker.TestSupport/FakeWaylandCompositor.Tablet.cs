using System.Buffers.Binary;

namespace SharpMarker.TestSupport;

/// <summary>The server-created tablet tree. Children use the server's id range, never the client's allocator.</summary>
internal sealed record FakeTabletTree( uint Tablet, uint Tool, uint Pad, uint Group, uint Ring, uint Strip );

internal sealed partial class FakeWaylandCompositor
{
    private const uint FirstServerId = 0xff000000;

    private uint _nextTabletId = FirstServerId;

    private uint _tabletSeat;

    private readonly Dictionary<uint, uint> _tabletParents = [];

    private int _tabletCreated;

    private int _tabletDestroyed;

    public int TabletObjectsCreated => Volatile.Read( ref _tabletCreated );

    public int TabletObjectsDestroyed => Volatile.Read( ref _tabletDestroyed );

    public FakeTabletTree? TabletTree { get; private set; }

    /// <summary>Adds a complete tree before the next roundtrip reply, while the seat and connection stay alive.</summary>
    public void AddTabletTree( bool eraser = false, bool pressure = true ) => _posted.Enqueue( ( ) =>
    {
        if ( _tabletSeat == 0 )
        {
            throw new InvalidOperationException( "The client has no tablet seat." );
        }

        var tablet = OfferTabletObject( _tabletSeat, 0, "zwp_tablet_v2" );
        Send( tablet, 0, Str( "Fake tablet" ) );
        Send( tablet, 3 );
        var tool = OfferTabletObject( _tabletSeat, 1, "zwp_tablet_tool_v2" );
        Send( tool, 0, U32( eraser ? 0x141u : 0x140u ) );
        if ( pressure )
        {
            Send( tool, 3, U32( 2 ) );
        }

        Send( tool, 4 );
        var pad = OfferTabletObject( _tabletSeat, 2, "zwp_tablet_pad_v2" );
        var group = OfferTabletObject( pad, 0, "zwp_tablet_pad_group_v2" );
        var ring = OfferTabletObject( group, 1, "zwp_tablet_pad_ring_v2" );
        var strip = OfferTabletObject( group, 2, "zwp_tablet_pad_strip_v2" );
        Send( group, 3, U32( 1 ) );
        Send( group, 4 );
        Send( pad, 2, U32( 2 ) );
        Send( pad, 3 );
        TabletTree = new( tablet, tool, pad, group, ring, strip );
    } );

    public void RemoveTabletTree( FakeTabletTree tree, bool repeat = false ) => _posted.Enqueue( ( ) =>
    {
        Send( tree.Pad, 7 );
        Send( tree.Tool, 5 );
        Send( tree.Tablet, 4 );
        if ( repeat )
        {
            Send( tree.Pad, 7 );
            Send( tree.Tool, 5 );
            Send( tree.Tablet, 4 );
        }
    } );

    private uint OfferTabletObject( uint parent, ushort opcode, string name )
    {
        var id = _nextTabletId++;
        _objects.Add( id, name );
        _tabletParents.Add( id, parent );
        Interlocked.Increment( ref _tabletCreated );
        Send( parent, opcode, U32( id ) );

        return id;
    }

    private bool HandleTabletRequest( uint sender, string request, ReadOnlySpan<byte> args )
    {
        switch ( request )
        {
            case "zwp_tablet_manager_v2/0":
                Record( "zwp_tablet_manager_v2.get_tablet_seat" );
                _tabletSeat = Create( args, "zwp_tablet_seat_v2" );

                return true;
            case "zwp_tablet_manager_v2/1" or "zwp_tablet_seat_v2/0"
                or "zwp_tablet_tool_v2/1" or "zwp_tablet_v2/0" or "zwp_tablet_pad_v2/1"
                or "zwp_tablet_pad_group_v2/0" or "zwp_tablet_pad_ring_v2/1" or "zwp_tablet_pad_strip_v2/1":
                DestroyTabletObject( sender );

                return true;
            case "zwp_tablet_tool_v2/0":
                Record( $"zwp_tablet_tool_v2.set_cursor serial={BinaryPrimitives.ReadUInt32LittleEndian( args )}" +
                        $" surface={BinaryPrimitives.ReadUInt32LittleEndian( args[4..] )}" );

                return true;
            default:
                return false;
        }
    }

    private void DestroyTabletObject( uint id )
    {
        if ( _tabletParents.ContainsValue( id ) || _tabletCursors.ContainsValue( id ) )
        {
            throw new InvalidOperationException( $"Tablet object {_objects[id]} destroyed before its children." );
        }

        Record( _objects[id] + ".destroy" );
        if ( _tabletParents.Remove( id ) )
        {
            Interlocked.Increment( ref _tabletDestroyed );
        }

        if ( id >= FirstServerId )
        {
            _objects.Remove( id );
        }
        else
        {
            Destroy( id );
        }
    }
}
