using global::Wayland;
using TabletUnstable;

namespace SharpMarker.Platform.Wayland;

/// <summary>Owns every server-created tablet proxy, including the unused pad tree, on the dispatch thread.</summary>
internal sealed class TabletSeat : IDisposable, ZwpTabletSeatV2.IEvents
{
    private readonly ZwpTabletSeatV2 _seat;

    private readonly HashSet<IDisposable> _devices = [];

    private bool _disposed;

    private readonly SeatInput _input;

    internal TabletSeat( ZwpTabletSeatV2 seat, SeatInput input )
    {
        _seat = seat;
        _input = input;
        seat.Events = this;
    }

    public void OnTabletAdded( ZwpTabletV2 id ) => _devices.Add( new Tablet( id, Forget ) );

    public void OnToolAdded( ZwpTabletToolV2 id ) => _devices.Add( new SeatInput.TabletTool( id, Forget, _input ) );

    internal IEnumerable<SeatInput.TabletTool> Tools => _devices.OfType<SeatInput.TabletTool>( );

    internal bool HasHoverOn( WlSurface surface )
    {
        foreach ( var device in _devices )
        {
            if ( device is SeatInput.TabletTool tool && tool.Hovers( surface ) )
            {
                return true;
            }
        }

        return false;
    }

    public void OnPadAdded( ZwpTabletPadV2 id ) => _devices.Add( new TabletPad( id, Forget ) );

    private void Forget( IDisposable device ) => _devices.Remove( device );

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        foreach ( var device in _devices.ToArray( ) )
        {
            device.Dispose( );
        }

        _devices.Clear( );
        _seat.Destroy( );
    }

    private sealed class Tablet : IDisposable, ZwpTabletV2.IEvents
    {
        private readonly ZwpTabletV2 _tablet;

        private readonly Action<IDisposable> _forget;

        private bool _disposed;

        internal Tablet( ZwpTabletV2 tablet, Action<IDisposable> forget )
        {
            _tablet = tablet;
            _forget = forget;
            tablet.Events = this;
        }

        public void OnName( string name )
        {
        }

        public void OnId( uint vid, uint pid )
        {
        }

        public void OnPath( string path )
        {
        }

        public void OnDone( )
        {
        }

        public void OnRemoved( ) => Dispose( );

        public void Dispose( )
        {
            if ( _disposed )
            {
                return;
            }

            _disposed = true;
            _tablet.Destroy( );
            _forget( this );
        }
    }
}
