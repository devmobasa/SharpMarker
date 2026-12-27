using System.Runtime.CompilerServices;
using global::Wayland;
using global::Wayland.SourceGenerator;
using WlrLayerShellUnstable;
using WlrScreencopyUnstable;
using WlrVirtualPointerUnstable;
using XdgShell;

namespace Wayscriber.Platform.Wayland;

/// <summary>These children inherit the negotiated parent version; the vendored generator always requests its compiled maximum.</summary>
internal static unsafe class WaylandChildRequests
{
    internal static WlSurface CreateBoundSurface( this WlCompositor parent ) =>
        Create( parent, 0, WlSurface.BindFactory, [WlArgument.NewId] );

    internal static WlPointer GetBoundPointer( this WlSeat parent ) =>
        Create( parent, 0, WlPointer.BindFactory, [WlArgument.NewId] );

    internal static WlKeyboard GetBoundKeyboard( this WlSeat parent ) =>
        Create( parent, 1, WlKeyboard.BindFactory, [WlArgument.NewId] );

    internal static WlTouch GetBoundTouch( this WlSeat parent ) =>
        Create( parent, 2, WlTouch.BindFactory, [WlArgument.NewId] );

    internal static XdgSurface GetBoundXdgSurface( this XdgWmBase parent, WlSurface surface ) =>
        Create( parent, 2, XdgSurface.BindFactory, [WlArgument.NewId, surface] );

    internal static XdgToplevel GetBoundToplevel( this XdgSurface parent ) =>
        Create( parent, 1, XdgToplevel.BindFactory, [WlArgument.NewId] );

    internal static ZwlrLayerSurfaceV1 GetBoundLayerSurface( this ZwlrLayerShellV1 parent, WlSurface surface, WlOutput? output,
        ZwlrLayerShellV1.LayerEnum layer, string name )
    {
        using var utf8 = new Utf8Buffer( name );

        return Create( parent, 0, ZwlrLayerSurfaceV1.BindFactory, [WlArgument.NewId, surface, output, ( uint ) layer, utf8] );
    }

    /// <summary>A wlr-screencopy frame of the whole output, without the cursor, at the manager's version: before 3 it never sends buffer_done.</summary>
    internal static ZwlrScreencopyFrameV1 CaptureBoundOutput( this ZwlrScreencopyManagerV1 parent, WlOutput output ) =>
        Create( parent, 0, ZwlrScreencopyFrameV1.BindFactory, [WlArgument.NewId, 0, output] );

    /// <summary>A virtual pointer inheriting the manager's version, bypassing the generator's allow-null quirk for <c>seat</c>.</summary>
    internal static ZwlrVirtualPointerV1 CreateBoundVirtualPointer( this ZwlrVirtualPointerManagerV1 parent, WlSeat seat ) =>
        Create( parent, 0, ZwlrVirtualPointerV1.BindFactory, [seat, WlArgument.NewId] );

    private static T Create<T>( WlProxy parent, uint opcode, IBindFactory<T> factory, ReadOnlySpan<WlArgument> arguments ) where T : WlProxy
    {
        var info = factory.GetInterface( );
        var version = Math.Min( parent.Version, info->Version );
        fixed ( WlArgument* args = arguments )
        {
            var handle = LibWayland.wl_proxy_marshal_array_constructor_versioned( parent.Handle, opcode, args, ref Unsafe.AsRef<WlInterface>( info ),
                ( uint ) version );

            if ( handle == IntPtr.Zero )
            {
                throw new WaylandException( "Child proxy creation failed." );
            }

            return factory.Create( handle, version );
        }
    }
}
