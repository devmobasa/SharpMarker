namespace Wayscriber.TestSupport;

internal sealed partial class FakeWaylandCompositor
{
    internal void CompleteCallback( uint callback )
    {
        Send( callback, 0, U32( NextSerial( ) ) );
        Send( DisplayId, 1, U32( callback ) );
    }

    internal void PointerMotionOnly( int x, int y ) =>
        Send( RequirePointer( ), 2, U32( 0 ), Fixed( x ), Fixed( y ) );

    internal void PointerFrame( ) => Send( RequirePointer( ), 5 );

    internal void PointerAxis( uint axis, double value ) =>
        Send( RequirePointer( ), 4, U32( 0 ), U32( axis ), I32( ( int ) Math.Round( value * 256 ) ) );

    internal void PointerAxisSource( uint source ) =>
        Send( RequirePointer( ), 6, U32( source ) );

    internal void PointerAxisStop( uint axis ) =>
        Send( RequirePointer( ), 7, U32( 0 ), U32( axis ) );

    internal void PointerAxisDiscrete( uint axis, int discrete ) =>
        Send( RequirePointer( ), 8, U32( axis ), I32( discrete ) );

    internal void PointerAxisValue120( uint axis, int value120 ) =>
        Send( RequirePointer( ), 9, U32( axis ), I32( value120 ) );
}
