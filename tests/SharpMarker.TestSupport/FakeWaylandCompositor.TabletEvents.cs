using System.Buffers.Binary;

namespace SharpMarker.TestSupport;

internal sealed record FakeTabletFrame
{
    private const uint InitialSerial = 77;

    public (int X, int Y)? Position { get; init; }

    public string? OutputName { get; init; }

    public uint? Pressure { get; init; }

    public bool? Down { get; init; }

    public bool? Near { get; init; }

    public (uint Code, bool Pressed)? Button { get; init; }

    public uint Serial { get; init; } = InitialSerial;
}

internal sealed partial class FakeWaylandCompositor
{
    private readonly Dictionary<uint, uint> _tabletCursors = [];

    /// <summary>A real batch of wire events: pressure before down, and up before proximity-out and frame.</summary>
    public void TabletFrame( FakeTabletTree tree, FakeTabletFrame frame ) => _posted.Enqueue( ( ) =>
    {
        if ( frame.Near == true )
        {
            Send( tree.Tool, 6, U32( frame.Serial ), U32( tree.Tablet ), U32( RequireOverlaySurface( frame.OutputName ) ) );
        }

        if ( frame.Position is { } position )
        {
            Send( tree.Tool, 10, Fixed( position.X ), Fixed( position.Y ) );
        }

        if ( frame.Pressure is { } pressure )
        {
            Send( tree.Tool, 11, U32( pressure ) );
        }

        if ( frame.Down is { } down )
        {
            Send( tree.Tool, down ? ( ushort ) 8 : ( ushort ) 9, down ? [U32( frame.Serial )] : [] );
        }

        if ( frame.Button is { } button )
        {
            Send( tree.Tool, 17, U32( frame.Serial ), U32( button.Code ), U32( button.Pressed ? 1u : 0u ) );
        }

        if ( frame.Near == false )
        {
            Send( tree.Tool, 7 );
        }

        Send( tree.Tool, 18, U32( 1 ) );
    } );

    private bool HandleTabletCursorRequest( uint sender, string request, ReadOnlySpan<byte> args )
    {
        if ( request == "wp_cursor_shape_manager_v1/2" )
        {
            var id = Create( args, "wp_cursor_shape_device_v1" );
            var tool = BinaryPrimitives.ReadUInt32LittleEndian( args[4..] );
            _tabletCursors.Add( id, tool );
            Record( $"get_tablet_cursor tool={tool}" );

            return true;
        }

        if ( !_tabletCursors.TryGetValue( sender, out var target ) )
        {
            return false;
        }

        if ( request == "wp_cursor_shape_device_v1/1" )
        {
            Record( $"tablet_cursor.set_shape serial={BinaryPrimitives.ReadUInt32LittleEndian( args )}" +
                    $" shape={BinaryPrimitives.ReadUInt32LittleEndian( args[4..] )} tool={target}" );

            return true;
        }

        if ( request == "wp_cursor_shape_device_v1/0" )
        {
            _tabletCursors.Remove( sender );
            Record( "tablet_cursor.destroy" );
            Destroy( sender );

            return true;
        }

        return false;
    }
}
