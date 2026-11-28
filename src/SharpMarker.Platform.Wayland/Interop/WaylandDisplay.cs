using System.Runtime.InteropServices;
using global::Wayland;
using global::Wayland.SourceGenerator;
using Microsoft.Extensions.Logging;
using SharpMarker.Foundation;

namespace SharpMarker.Platform.Wayland;

internal sealed class WaylandDisplay : IDisposable
{
    private readonly IntPtr _handle;

    private bool _disposed;

    private WaylandDisplay( IntPtr handle )
    {
        _handle = handle;
    }

    public static WaylandDisplay Connect( string? name, ILogger logger )
    {
        var handle = LibWayland.wl_display_connect( name );
        if ( handle == IntPtr.Zero )
        {
            throw new WaylandException( "wl_display_connect returned null." );
        }

        var display = new WaylandDisplay( handle );
        using var guard = new FailureGuard<WaylandDisplay>( display );
        logger.LogDebug( "Connected to Wayland display {Handle}.", handle );

        guard.Keep( );

        return display;
    }

    public unsafe WlRegistry CreateRegistry( )
    {
        WlArgument* args = stackalloc WlArgument[] { WlArgument.NewId };

        var registryHandle = LibWayland.wl_proxy_marshal_array_constructor_versioned(
            _handle, 1, args, ref WlRegistry.WlInterface, ( uint ) WlRegistry.WlInterface.Version );

        if ( registryHandle == IntPtr.Zero )
        {
            throw new WaylandException( "wl_display.get_registry returned null." );
        }

        return new WlRegistry( registryHandle, WlRegistry.WlInterface.Version );
    }

    public int Roundtrip( ) => LibWayland.CompleteDispatch( LibWayland.wl_display_roundtrip( _handle ) );

    public unsafe WlCallback Sync( )
    {
        WlArgument* args = stackalloc WlArgument[] { WlArgument.NewId };
        var callback = LibWayland.wl_proxy_marshal_array_constructor_versioned(
            _handle, DisplayRequests.Sync, args, ref WlCallback.WlInterface, ( uint ) WlCallback.WlInterface.Version );

        if ( callback == IntPtr.Zero )
        {
            throw new WaylandException( "wl_display.sync returned null." );
        }

        return new WlCallback( callback, WlCallback.WlInterface.Version );
    }

    public int Flush( ) => LibWayland.wl_display_flush( _handle );

    public WaylandFlushResult TryFlush( )
    {
        var result = LibWayland.wl_display_flush( _handle );

        return new WaylandFlushResult( result, result == -1 ? Marshal.GetLastPInvokeError( ) : 0 );
    }

    public int Dispatch( ) => LibWayland.CompleteDispatch( LibWayland.wl_display_dispatch( _handle ) );

    public int DispatchPending( ) => LibWayland.CompleteDispatch( LibWayland.wl_display_dispatch_pending( _handle ) );

    public int GetFileDescriptor( ) => LibWayland.wl_display_get_fd( _handle );

    public int PrepareRead( ) => LibWayland.wl_display_prepare_read( _handle );

    public int ReadEvents( ) => LibWayland.wl_display_read_events( _handle );

    public void CancelRead( ) => LibWayland.wl_display_cancel_read( _handle );

    public void Disconnect( )
    {
        if ( _disposed )
        {
            return;
        }

        LibWayland.wl_display_disconnect( _handle );
        _disposed = true;
    }

    public void Dispose( ) => Disconnect( );
}

file static class DisplayRequests
{
    internal const uint Sync = 0;
}

internal readonly record struct WaylandFlushResult( int Result, int Error )
{
    private const int Eagain = 11;

    public bool Succeeded => Result >= 0;

    public bool WouldBlock => Result == -1 && Error == Eagain;
}
