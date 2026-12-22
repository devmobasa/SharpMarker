using System.Runtime.InteropServices;
using global::Wayland;
using global::Wayland.SourceGenerator;
using Microsoft.Extensions.Logging;
using SharpMarker.Foundation;

namespace SharpMarker.Platform.Wayland;

internal sealed partial class WaylandDisplay : IDisposable
{
    private const string LibWaylandClient = "libwayland-client.so.0";

    /// <summary>libwayland's error once the compositor reported a protocol error; one on wl_display itself has other numbers.</summary>
    private const int Eproto = 71;

    private readonly IntPtr _handle;

    /// <summary>A prepared read waits for its events or its cancellation.</summary>
    private bool _reading;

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

    public WlRegistry CreateRegistry( )
    {
        var registryHandle = Construct( DisplayRequests.GetRegistry, ref WlRegistry.WlInterface );
        if ( registryHandle == IntPtr.Zero )
        {
            throw new WaylandException( "wl_display.get_registry returned null." );
        }

        return new WlRegistry( registryHandle, WlRegistry.WlInterface.Version );
    }

    public int Roundtrip( ) => LibWayland.CompleteDispatch( LibWayland.wl_display_roundtrip( _handle ) );

    public WlCallback Sync( )
    {
        var callback = Construct( DisplayRequests.Sync, ref WlCallback.WlInterface );
        if ( callback == IntPtr.Zero )
        {
            throw new WaylandException( "wl_display.sync returned null." );
        }

        return new WlCallback( callback, WlCallback.WlInterface.Version );
    }

    /// <summary>Sends a request of wl_display whose one argument is the object it makes.</summary>
    private unsafe IntPtr Construct( uint request, ref WlInterface made )
    {
        WlArgument* args = stackalloc WlArgument[] { WlArgument.NewId };

        return LibWayland.wl_proxy_marshal_array_constructor_versioned( _handle, request, args, ref made, ( uint ) made.Version );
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

    public int PrepareRead( )
    {
        var result = LibWayland.wl_display_prepare_read( _handle );
        _reading = result == 0;

        return result;
    }

    public int ReadEvents( )
    {
        _reading = false;

        return LibWayland.wl_display_read_events( _handle );
    }

    /// <summary>Gives up the prepared read, when one still waits.</summary>
    public void CancelRead( )
    {
        if ( !_reading )
        {
            return;
        }

        _reading = false;
        LibWayland.wl_display_cancel_read( _handle );
    }

    /// <summary>
    /// What to throw when <paramref name="step"/> found the connection dead. A compositor sends its protocol error and then closes, so the
    /// events still waiting are read first. The message names the interface, the object and the error's number; the compositor's own text
    /// stays out, as it can quote what a request held.
    /// </summary>
    internal ConnectionLostException Lost( string step )
    {
        Exception? handlerFailure = null;
        try
        {
            ReadLastEvents( );
        }
        catch ( Exception error ) when ( !WaylandOverlayRuntime.ContainsOutOfMemory( error ) )
        {
            handlerFailure = error;
        }

        var reason = LostReason( );

        return new( reason is null ? step : $"{step} {reason}", handlerFailure );
    }

    private void ReadLastEvents( )
    {
        CancelRead( );
        while ( wl_display_get_error( _handle ) == 0 )
        {
            if ( PrepareRead( ) == 0 )
            {
                ReadEvents( );
            }

            if ( DispatchPending( ) <= 0 )
            {
                return;
            }
        }
    }

    private string? LostReason( )
    {
        var error = wl_display_get_error( _handle );
        if ( error == 0 )
        {
            return null;
        }

        var code = wl_display_get_protocol_error( _handle, out var type, out var id );
        if ( type != IntPtr.Zero )
        {
            return $"The compositor reported protocol error {code} on {InterfaceName( type )}@{id}.";
        }

        // libwayland knows no interface for an object that the client has destroyed.
        return error == Eproto
            ? $"The compositor reported protocol error {code} on a destroyed object."
            : $"The connection to the compositor failed (errno {error}).";
    }

    private static unsafe string InterfaceName( IntPtr type ) => WaylandRegistryExtensions.NameOf( in *( WlInterface* ) type );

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

    [LibraryImport( LibWaylandClient )]
    private static partial int wl_display_get_error( IntPtr display );

    [LibraryImport( LibWaylandClient )]
    private static partial uint wl_display_get_protocol_error( IntPtr display, out IntPtr type, out uint id );
}

/// <summary>The connection to the compositor is gone; the message says why, as far as libwayland knows.</summary>
internal sealed class ConnectionLostException( string message, Exception? handlerFailure ) : IOException( message, handlerFailure );

file static class DisplayRequests
{
    internal const uint Sync = 0;

    internal const uint GetRegistry = 1;
}

internal readonly record struct WaylandFlushResult( int Result, int Error )
{
    private const int Eagain = 11;

    public bool Succeeded => Result >= 0;

    public bool WouldBlock => Result == -1 && Error == Eagain;
}
