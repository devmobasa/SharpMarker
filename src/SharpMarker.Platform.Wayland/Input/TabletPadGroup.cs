using global::Wayland;
using global::Wayland.SourceGenerator;
using TabletUnstable;

namespace SharpMarker.Platform.Wayland;

internal sealed class TabletPadGroup : IDisposable, ZwpTabletPadGroupV2.IEvents
{
    private readonly ZwpTabletPadGroupV2 _proxy;

    private bool _disposed;

    private readonly List<ZwpTabletPadRingV2> _rings = [];

    private readonly List<ZwpTabletPadStripV2> _strips = [];

    internal TabletPadGroup( ZwpTabletPadGroupV2 proxy )
    {
        _proxy = proxy;
        proxy.Events = this;
    }

    public void OnButtons( ReadOnlySpan<byte> buttons )
    {
    }

    public void OnRing( TabletUnstable.ZwpTabletPadRingV2 ring )
    {
        _rings.Add( ring );
    }

    public void OnStrip( TabletUnstable.ZwpTabletPadStripV2 strip )
    {
        _strips.Add( strip );
    }

    public void OnModes( uint modes )
    {
    }

    public void OnDone( )
    {
    }

    public void OnModeSwitch( uint time, uint serial, uint mode )
    {
    }

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        foreach ( var ring in _rings )
        {
            ring.Destroy( );
        }

        foreach ( var strip in _strips )
        {
            strip.Destroy( );
        }

        _rings.Clear( );
        _strips.Clear( );
        _proxy.Destroy( );
    }
}
