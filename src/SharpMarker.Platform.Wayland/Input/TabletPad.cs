using global::Wayland;
using global::Wayland.SourceGenerator;
using TabletUnstable;

namespace SharpMarker.Platform.Wayland;

internal sealed class TabletPad : IDisposable, ZwpTabletPadV2.IEvents
{
    private readonly ZwpTabletPadV2 _proxy;

    private readonly Action<IDisposable> _forget;

    private bool _disposed;

    private readonly List<IDisposable> _children = [];

    internal TabletPad( ZwpTabletPadV2 proxy, Action<IDisposable> forget )
    {
        _proxy = proxy;
        _forget = forget;
        proxy.Events = this;
    }

    public void OnGroup( TabletUnstable.ZwpTabletPadGroupV2 padGroup )
    {
        _children.Add( new TabletPadGroup( padGroup ) );
    }

    public void OnPath( string path )
    {
    }

    public void OnButtons( uint buttons )
    {
    }

    public void OnDone( )
    {
    }

    public void OnButton( uint time, uint button, ZwpTabletPadV2.ButtonStateEnum state )
    {
    }

    public void OnEnter( uint serial, TabletUnstable.ZwpTabletV2 tablet, WlSurface surface )
    {
    }

    public void OnLeave( uint serial, WlSurface surface )
    {
    }

    public void OnRemoved( )
    {
        Dispose( );
    }

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        foreach ( var child in _children )
        {
            child.Dispose( );
        }

        _children.Clear( );
        _proxy.Destroy( );
        _forget( this );
    }
}
