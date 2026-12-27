using System.Buffers.Binary;
using System.Text;

namespace Wayscriber.TestSupport;

/// <summary>Virtual-pointer, KWin fake-input and held <c>wl_display.sync</c> handling for wheel-replay tests.</summary>
internal sealed class FakeWheelReplay( FakeWaylandCompositor server )
{
    private readonly Queue<uint> _heldSyncs = [];

    private readonly Lock _syncLock = new( );

    private bool _holdSyncs;

    internal bool HoldSyncs
    {
        get => Volatile.Read( ref _holdSyncs );
        set => Volatile.Write( ref _holdSyncs, value );
    }

    internal int HeldSyncCount
    {
        get
        {
            lock ( _syncLock )
            {
                return _heldSyncs.Count;
            }
        }
    }

    internal bool TryHoldSync( uint callback )
    {
        if ( !HoldSyncs )
        {
            return false;
        }

        lock ( _syncLock )
        {
            _heldSyncs.Enqueue( callback );
        }

        return true;
    }

    internal uint DequeueSync( )
    {
        lock ( _syncLock )
        {
            return _heldSyncs.Dequeue( );
        }
    }

    internal void AnswerNextSync( ) => server.CompleteCallback( DequeueSync( ) );

    internal void AnswerAllSyncs( )
    {
        while ( true )
        {
            uint callback;
            lock ( _syncLock )
            {
                if ( !_heldSyncs.TryDequeue( out callback ) )
                {
                    return;
                }
            }

            server.CompleteCallback( callback );
        }
    }

    internal bool Handle( uint sender, string request, ReadOnlySpan<byte> args )
    {
        switch ( request )
        {
            case "zwlr_virtual_pointer_manager_v1/0": // create_virtual_pointer(seat, new_id)
                var seat = BinaryPrimitives.ReadUInt32LittleEndian( args );
                server.Create( args[4..], "zwlr_virtual_pointer_v1" );
                server.Record( $"zwlr_virtual_pointer_manager_v1.create_virtual_pointer seat={seat}" );

                return true;
            case "zwlr_virtual_pointer_manager_v1/1": // destroy
                server.Record( "zwlr_virtual_pointer_manager_v1.destroy" );
                server.Destroy( sender );

                return true;
            case "zwlr_virtual_pointer_v1/0": // motion(time, dx, dy)
                var dx = BinaryPrimitives.ReadInt32LittleEndian( args[4..] ) / 256d;
                var dy = BinaryPrimitives.ReadInt32LittleEndian( args[8..] ) / 256d;
                server.Record( FormattableString.Invariant( $"zwlr_virtual_pointer_v1.motion dx={dx} dy={dy}" ) );

                return true;
            case "zwlr_virtual_pointer_v1/3": // axis(time, axis, value)
                var axis = BinaryPrimitives.ReadUInt32LittleEndian( args[4..] );
                var value = BinaryPrimitives.ReadInt32LittleEndian( args[8..] ) / 256d;
                server.Record( FormattableString.Invariant( $"zwlr_virtual_pointer_v1.axis {axis} {value}" ) );

                return true;
            case "zwlr_virtual_pointer_v1/4": // frame
                server.Record( "zwlr_virtual_pointer_v1.frame" );

                return true;
            case "zwlr_virtual_pointer_v1/5": // axis_source
                server.Record( $"zwlr_virtual_pointer_v1.axis_source {BinaryPrimitives.ReadUInt32LittleEndian( args )}" );

                return true;
            case "zwlr_virtual_pointer_v1/6": // axis_stop
                server.Record( $"zwlr_virtual_pointer_v1.axis_stop {BinaryPrimitives.ReadUInt32LittleEndian( args[4..] )}" );

                return true;
            case "zwlr_virtual_pointer_v1/7": // axis_discrete(time, axis, value, discrete)
                var discreteAxis = BinaryPrimitives.ReadUInt32LittleEndian( args[4..] );
                var discreteValue = BinaryPrimitives.ReadInt32LittleEndian( args[8..] ) / 256d;
                var discrete = BinaryPrimitives.ReadInt32LittleEndian( args[12..] );
                server.Record( FormattableString.Invariant( $"zwlr_virtual_pointer_v1.axis_discrete {discreteAxis} {discreteValue} {discrete}" ) );

                return true;
            case "zwlr_virtual_pointer_v1/8": // destroy
                server.Record( "zwlr_virtual_pointer_v1.destroy" );
                server.Destroy( sender );

                return true;
            case "org_kde_kwin_fake_input/0": // authenticate(app, reason)
                var appLength = ( int ) BinaryPrimitives.ReadUInt32LittleEndian( args );
                var app = Encoding.UTF8.GetString( args.Slice( 4, appLength - 1 ) );
                var reasonOffset = 4 + ((appLength + 3) & ~3);
                var reasonLength = ( int ) BinaryPrimitives.ReadUInt32LittleEndian( args[reasonOffset..] );
                var reason = Encoding.UTF8.GetString( args.Slice( reasonOffset + 4, reasonLength - 1 ) );
                server.Record( $"org_kde_kwin_fake_input.authenticate {app}: {reason}" );

                return true;
            case "org_kde_kwin_fake_input/1": // pointer_motion(dx, dy)
                var kdx = BinaryPrimitives.ReadInt32LittleEndian( args ) / 256d;
                var kdy = BinaryPrimitives.ReadInt32LittleEndian( args[4..] ) / 256d;
                server.Record( FormattableString.Invariant( $"org_kde_kwin_fake_input.pointer_motion dx={kdx} dy={kdy}" ) );

                return true;
            case "org_kde_kwin_fake_input/3": // axis(axis, value)
                var kAxis = BinaryPrimitives.ReadUInt32LittleEndian( args );
                var kValue = BinaryPrimitives.ReadInt32LittleEndian( args[4..] ) / 256d;
                server.Record( FormattableString.Invariant( $"org_kde_kwin_fake_input.axis {kAxis} {kValue}" ) );

                return true;
            case "org_kde_kwin_fake_input/11": // destroy (since v5)
                server.Record( "org_kde_kwin_fake_input.destroy" );
                server.Destroy( sender );

                return true;
            default:
                return false;
        }
    }
}
